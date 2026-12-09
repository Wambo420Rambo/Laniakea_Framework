using System.Runtime.InteropServices;
using ImGuiNET;

namespace Laniakea.Rendering;

// LaniakeaOptions.Glyphs and LaniakeaOptions.Fonts: which characters are baked, from which files.
internal static partial class Fonts
{
    /// <summary>A second font merged into each main font for scripts it doesn't have (Japanese, Chinese, Korean).</summary>
    internal readonly record struct MergedFont(string File, IntPtr Ranges);

    /// <summary>
    /// The code point ranges baked from the main font for <paramref name="glyphs"/>,
    /// as (first, last) pairs. Latin-1, punctuation, arrows and shapes are always there.
    /// </summary>
    internal static ushort[] RangeList(Glyphs glyphs)
    {
        var list = new List<ushort> { 0x0020, 0x00FF };
        if (glyphs.HasFlag(Glyphs.LatinExtended))
            list.AddRange([0x0100, 0x024F, 0x0300, 0x036F, 0x1E00, 0x1EFF]); // Extended-A/B, combining marks, Vietnamese
        if (glyphs.HasFlag(Glyphs.Greek))
            list.AddRange([0x0370, 0x03FF]);
        if (glyphs.HasFlag(Glyphs.Cyrillic))
            list.AddRange([0x0400, 0x052F, 0x2DE0, 0x2DFF, 0xA640, 0xA69F]);
        list.AddRange([0x2000, 0x206F, 0x20A0, 0x20CF, 0x2190, 0x2199, 0x25A0, 0x25FF]); // punctuation, currency, arrows, shapes
        return Sorted(list);
    }

    /// <summary>The Windows font files tried, in order, for each merged script.</summary>
    internal static (Glyphs Script, string[] Files)[] SystemFiles() =>
    [
        (Glyphs.Japanese, ["YuGothM.ttc", "YuGothR.ttc", "meiryo.ttc", "msgothic.ttc"]),
        (Glyphs.Chinese, ["msyh.ttc", "msyhl.ttc", "simsun.ttc"]),
        (Glyphs.Korean, ["malgun.ttf", "gulim.ttc"]),
    ];

    private static ushort[] Sorted(List<ushort> pairs)
    {
        var ranges = new List<(ushort First, ushort Last)>();
        for (var i = 0; i < pairs.Count; i += 2) ranges.Add((pairs[i], pairs[i + 1]));
        return ranges.OrderBy(r => r.First).SelectMany(r => new[] { r.First, r.Last }).ToArray();
    }

    private static string SystemFolder()
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        return string.IsNullOrEmpty(system) ? @"C:\Windows\Fonts" : system;
    }

    // The app's own files, where it named any; Laniakea UI's otherwise.
    private static (string?, string?, string?) Chosen(State s, string? regular, string? medium, string? semibold)
    {
        if (s.Files is not { } files) return (regular, medium, semibold);
        var mine = Existing(s, files.Regular);
        var mineMedium = Existing(s, files.Medium) ?? mine;
        var mineSemibold = Existing(s, files.SemiBold) ?? mineMedium;
        return (mine ?? regular, mineMedium ?? medium, mineSemibold ?? semibold);
    }

    // The file's full path, or null (reported once) when it was named but isn't there.
    private static string? Existing(State s, string? file)
    {
        if (string.IsNullOrWhiteSpace(file)) return null;
        var path = Path.IsPathRooted(file) ? file : Path.Combine(AppContext.BaseDirectory, file);
        if (File.Exists(path)) return path;
        Report(s, $"Font file not found: {path}. Using the default font.");
        return null;
    }

    private static IntPtr MainRanges(State s)
    {
        if (s.MainRanges != IntPtr.Zero && s.MainRangesFor == s.Glyphs) return s.MainRanges;
        s.MainRanges = Unmanaged(RangeList(s.Glyphs)); // never freed: ImGui keeps the pointer for the atlas's life
        s.MainRangesFor = s.Glyphs;
        return s.MainRanges;
    }

    private static List<MergedFont> MergedFonts(State s, string system)
    {
        var merged = new List<MergedFont>();
        var io = ImGui.GetIO();
        var mine = Existing(s, s.Files?.Fallback);
        foreach (var (script, files) in SystemFiles())
        {
            if (!s.Glyphs.HasFlag(script)) continue;
            var file = mine ?? files.Select(name => Path.Combine(system, name)).FirstOrDefault(File.Exists);
            if (file is null)
            {
                Report(s, $"No font for {script} text was found. Set LaniakeaOptions.Fonts.Fallback to a font file that has it.");
                continue;
            }

            var ranges = script switch
            {
                Glyphs.Japanese => io.Fonts.GetGlyphRangesJapanese(),
                Glyphs.Chinese => io.Fonts.GetGlyphRangesChineseSimplifiedCommon(),
                _ => io.Fonts.GetGlyphRangesKorean(),
            };
            merged.Add(new MergedFont(file, ranges));
        }

        return merged;
    }

    // Adds each merged font into the font that was added last.
    private static unsafe void Merge(ImGuiIOPtr io, List<MergedFont> merged, float px)
    {
        foreach (var font in merged)
        {
            var config = new ImFontConfigPtr(ImGuiNative.ImFontConfig_ImFontConfig());
            try
            {
                config.MergeMode = true;
                config.OversampleH = 1;
                config.OversampleV = 1;
                config.PixelSnapH = true;
                io.Fonts.AddFontFromFileTTF(font.File, px, config, font.Ranges);
            }
            finally
            {
                config.Destroy();
            }
        }
    }

    private static void Report(State s, string message)
    {
        if (s.Reported) return;
        s.Reported = true;
        Host.Notifications.Show(message, NoticeKind.Error);
    }

    private static IntPtr Unmanaged(ushort[] pairs)
    {
        var memory = Marshal.AllocHGlobal((pairs.Length + 1) * sizeof(ushort));
        for (var i = 0; i < pairs.Length; i++) Marshal.WriteInt16(memory, i * 2, (short)pairs[i]);
        Marshal.WriteInt16(memory, pairs.Length * 2, 0);
        return memory;
    }
}
