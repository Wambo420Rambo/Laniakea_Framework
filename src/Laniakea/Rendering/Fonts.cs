using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// The three baked fonts. Inter ships next to the exe (Fonts/); Segoe UI is
/// the fallback, ImGui's built-in font the last resort.
/// </summary>
internal static partial class Fonts
{
    /// <summary>One app's fonts (kept in its <see cref="Host.LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public ImFontPtr Title;
        public ImFontPtr Body;
        public ImFontPtr Caption;
        public ImFontPtr BodyLarge;
        public ImFontPtr CaptionLarge;
        public bool Ready;
        public float Scale = 1f;
        public float Requested = 1f;
        public float TitleSize;
        public float BodySize;
        public float CaptionSize;

        /// <summary>The app's <see cref="LaniakeaOptions.Glyphs"/> and <see cref="LaniakeaOptions.Fonts"/>, set before the first <see cref="Load"/>.</summary>
        public Glyphs Glyphs;
        public FontFiles? Files;

        // The range lists handed to ImGui, kept for as long as the app runs (ImGui keeps the pointers).
        public IntPtr MainRanges;
        public Glyphs MainRangesFor = (Glyphs)(-1);
        public bool Reported;
    }

    private static State S => Host.LaniakeaContext.Current.Fonts;

    public static ImFontPtr Get(TextStyle style) => style switch
    {
        TextStyle.Title => S.Title,
        TextStyle.Caption => S.Caption,
        _ => S.Body,
    };

    /// <summary>How much bigger the large copies are baked: text scaled up to this stays sharp.</summary>
    public const float LargeFactor = 2f;

    /// <summary>Smallest pixel size handed to ImGui: a size that rounds below this would assert on a zero-size glyph.</summary>
    public const float MinFontPixels = 1f;

    /// <summary>
    /// The font to draw <paramref name="style"/> at <paramref name="pixels"/>
    /// (layout pixels): the large copy when the normal one would be stretched.
    /// </summary>
    public static ImFontPtr For(TextStyle style, float pixels)
    {
        var normal = Get(style);
        if (pixels * S.Scale <= normal.FontSize * 1.01f) return normal;
        var large = style == TextStyle.Caption ? S.CaptionLarge : S.BodyLarge;
        unsafe { return large.NativePtr == null ? normal : large; }
    }

    /// <summary>The size <paramref name="font"/> is laid out at: a large copy at its normal font's size, so it can be scaled up afterwards.</summary>
    public static unsafe float LayoutSize(ImFontPtr font)
    {
        var size = font.FontSize / S.Scale;
        var large = font.NativePtr != null && (font.NativePtr == S.BodyLarge.NativePtr || font.NativePtr == S.CaptionLarge.NativePtr);
        return large ? size / LargeFactor : size;
    }

    /// <summary>False until the font atlas has been built on the render thread.</summary>
    public static bool Ready => S.Ready;

    /// <summary>The UI scale the fonts in the atlas were baked at (text is drawn at its size ÷ this).</summary>
    public static float Scale => S.Scale;

    /// <summary>The scale of the last <see cref="Load"/> (it takes effect a frame later).</summary>
    public static float Requested => S.Requested;

    /// <summary>The theme font sizes of the last <see cref="Load"/> (a change asks for a rebake).</summary>
    public static (float Title, float Body, float Caption) RequestedSizes =>
        (S.TitleSize, S.BodySize, S.CaptionSize);

    /// <summary>Bakes the three fonts at the theme's sizes × <paramref name="scale"/>. Can be called again to change the scale.</summary>
    public static void Load(ILaniakeaBackend backend, Theme theme, float scale = 1f)
    {
        // False while an earlier replacement is still waiting for its frame; the host asks again later.
        var state = S;
        if (!backend.RebuildFonts(() => Build(state, theme, scale))) return;
        state.Requested = scale;
        (state.TitleSize, state.BodySize, state.CaptionSize) = (theme.TitleFontSize, theme.BodyFontSize, theme.CaptionFontSize);
    }

    /// <summary>
    /// For tests with no overlay: ImGui's built-in font for all three styles,
    /// with the atlas built so frames can be drawn.
    /// </summary>
    internal static void UseBuiltIn()
    {
        var io = ImGui.GetIO();
        var s = S;
        s.Body = io.Fonts.AddFontDefault();
        s.Title = s.Body;
        s.Caption = s.Body;
        io.Fonts.GetTexDataAsRGBA32(out IntPtr _, out int _, out int _);
        io.Fonts.SetTexID(new IntPtr(1));
        s.Scale = 1f;
        s.Ready = true;
    }

    private static unsafe void Build(State state, Theme theme, float scale)
    {
        var io = ImGui.GetIO();
        var config = new ImFontConfigPtr(ImGuiNative.ImFontConfig_ImFontConfig());
        try
        {
            Build(state, io, config, theme, scale);
        }
        finally
        {
            config.Destroy();
        }
    }

    private static unsafe void Build(State s, ImGuiIOPtr io, ImFontConfigPtr config, Theme theme, float scale)
    {
        // Crisp small text: positions are snapped to whole pixels, so
        // oversampling only adds blur. A slightly stronger rasteriser keeps
        // thin strokes from washing out on the dark background.
        config.OversampleH = 1;
        config.OversampleV = 1;
        config.PixelSnapH = true;
        config.RasterizerMultiply = 1.15f;

        var shipped = Path.Combine(AppContext.BaseDirectory, "Fonts");
        var system = SystemFolder();

        string? Pick(params string[] files) => files.FirstOrDefault(File.Exists);

        var regular = Pick(Path.Combine(shipped, "Inter-Regular.ttf"), Path.Combine(system, "segoeui.ttf"));
        var medium = Pick(Path.Combine(shipped, "Inter-Medium.ttf"), Path.Combine(system, "seguisb.ttf")) ?? regular;
        var semibold = Pick(Path.Combine(shipped, "Inter-SemiBold.ttf"), Path.Combine(system, "seguisb.ttf")) ?? regular;
        (regular, medium, semibold) = Chosen(s, regular, medium, semibold);

        var ranges = MainRanges(s);
        var merged = MergedFonts(s, system);
        var fallback = io.Fonts.AddFontDefault(config); // always valid; stands in for any font that won't load

        unsafe ImFontPtr Load(string? file, float size, bool merge)
        {
            // A size that rounds to 0 (a tiny theme value) and a null result (a file that exists but won't parse)
            // both make ImGui assert or dereference null; fall back to the built-in font instead.
            if (file is null) return fallback;
            var px = MathF.Max(MinFontPixels, MathF.Round(size * scale));
            var font = io.Fonts.AddFontFromFileTTF(file, px, config, ranges);
            if (font.NativePtr == null) return fallback;
            if (merge) Merge(io, merged, px);
            return font;
        }

        if (regular is null)
        {
            // ImGui's built-in font only comes at 13 px, so it is not scaled.
            s.Body = fallback;
            s.Title = fallback;
            s.Caption = fallback;
            s.BodyLarge = default;
            s.CaptionLarge = default;
            scale = 1f;
        }
        else
        {
            s.Title = Load(semibold, theme.TitleFontSize, true);
            s.Body = Load(regular, theme.BodyFontSize, true);
            s.Caption = Load(medium, theme.CaptionFontSize, true);
            // Copies at twice the size for text drawn bigger (a scaled watermark, big ESP labels), so it isn't stretched.
            // Not with merged CJK fonts: they would make the atlas several times bigger; that text is scaled up instead.
            var large = merged.Count == 0;
            s.BodyLarge = large ? Load(regular, theme.BodyFontSize * LargeFactor, false) : default;
            s.CaptionLarge = large ? Load(medium, theme.CaptionFontSize * LargeFactor, false) : default;
        }

        io.NativePtr->FontDefault = s.Body.NativePtr;
        s.Scale = scale;
        s.Ready = true;
    }
}
