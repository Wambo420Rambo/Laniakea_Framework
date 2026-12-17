using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>LaniakeaOptions.Glyphs and Fonts, exclusive fullscreen, and the extras that are off until asked for.</summary>
[Collection(TestCategories.WindowsDesktopCollection)] // one ImGui context per process: ImGui.CreateContext is not thread-safe
public sealed class GlyphsAndFullscreenTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly LaniakeaContext _fontsContext = new();
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-glyphs-{Guid.NewGuid():N}");

    public GlyphsAndFullscreenTests()
    {
        _fontsContext.MakeCurrent();
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        _fontsContext.ReleaseCurrent();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static bool Covers(ushort[] ranges, int codePoint)
    {
        for (var i = 0; i < ranges.Length; i += 2)
            if (codePoint >= ranges[i] && codePoint <= ranges[i + 1]) return true;
        return false;
    }

    [Fact]
    public void Every_extra_is_off_until_the_developer_turns_it_on()
    {
        var options = new LaniakeaOptions();
        Assert.False(options.AutoSave);
        Assert.False(options.ConfigsPage);
        Assert.False(options.ThemePage);
        Assert.Null(options.ThemesFolder);
        Assert.Equal(Key.None, options.PanicKey);
        Assert.Equal(Glyphs.Latin, options.Glyphs);
        Assert.Null(options.Fonts);
        options.Validate();
    }

    [Fact]
    public void Latin_alone_keeps_western_text_and_leaves_other_scripts_out()
    {
        var ranges = Fonts.RangeList(Glyphs.Latin);
        Assert.True(Covers(ranges, 'ä'));
        Assert.True(Covers(ranges, '…'));
        Assert.True(Covers(ranges, '€'));
        Assert.False(Covers(ranges, 'Ł'));
        Assert.False(Covers(ranges, 'Ж'));
        Assert.False(Covers(ranges, 'Ω'));
    }

    [Theory]
    [InlineData(Glyphs.LatinExtended, 'Ł')] // Polish
    [InlineData(Glyphs.LatinExtended, 'ő')] // Hungarian
    [InlineData(Glyphs.LatinExtended, 'ş')] // Turkish
    [InlineData(Glyphs.LatinExtended, 'ệ')] // Vietnamese
    [InlineData(Glyphs.Greek, 'Ω')]
    [InlineData(Glyphs.Cyrillic, 'Ж')]
    [InlineData(Glyphs.Cyrillic, 'ї')] // Ukrainian
    public void Each_script_adds_its_letters(Glyphs glyphs, char letter) =>
        Assert.True(Covers(Fonts.RangeList(glyphs), letter));

    [Fact]
    public void The_range_list_is_sorted_pairs_for_imgui()
    {
        var ranges = Fonts.RangeList(Glyphs.LatinExtended | Glyphs.Greek | Glyphs.Cyrillic);
        Assert.Equal(0, ranges.Length % 2);
        for (var i = 0; i < ranges.Length; i += 2)
        {
            Assert.True(ranges[i] <= ranges[i + 1]);
            if (i > 0) Assert.True(ranges[i] > ranges[i - 1]);
        }
    }

    [Fact]
    public void Every_merged_script_has_windows_fonts_to_try()
    {
        var scripts = Fonts.SystemFiles().Select(entry => entry.Script).ToArray();
        Assert.Equal([Glyphs.Japanese, Glyphs.Chinese, Glyphs.Korean], scripts);
        Assert.All(Fonts.SystemFiles(), entry => Assert.NotEmpty(entry.Files));
    }

    // Builds the atlas for real in this test's own ImGui context.
    private sealed class BuildingBackend : ILaniakeaBackend
    {
        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => new(1);
        public void DestroyTexture(IntPtr texture) { }
        public void Close() { }

        public bool RebuildFonts(Action addFonts)
        {
            var fonts = ImGui.GetIO().Fonts;
            fonts.Clear();
            addFonts();
            Assert.True(fonts.Build());
            return true;
        }
    }

    private static unsafe bool Has(TextStyle style, char letter) =>
        Fonts.Get(style).FindGlyphNoFallback(letter).NativePtr != null;

    private static void Bake(Glyphs glyphs, FontFiles? files = null)
    {
        var state = LaniakeaContext.Current.Fonts;
        (state.Glyphs, state.Files, state.Reported) = (glyphs, files, false);
        try
        {
            Fonts.Load(new BuildingBackend(), Themes.Dark);
        }
        finally
        {
            (state.Glyphs, state.Files) = (Glyphs.Latin, null);
        }
    }

    [Fact]
    public void The_baked_fonts_draw_the_scripts_asked_for_and_only_those()
    {
        Bake(Glyphs.Latin);
        Assert.True(Has(TextStyle.Body, 'ü'));
        Assert.False(Has(TextStyle.Body, 'Ж'));

        Bake(Glyphs.LatinExtended | Glyphs.Cyrillic | Glyphs.Greek);
        foreach (var style in new[] { TextStyle.Body, TextStyle.Title, TextStyle.Caption })
        {
            Assert.True(Has(style, 'Ж'));
            Assert.True(Has(style, 'Ł'));
            Assert.True(Has(style, 'Ω'));
        }
    }

    [Fact]
    public void A_merged_fallback_font_is_baked_into_every_style_and_the_large_copies_are_left_out()
    {
        // Inter stands in for a CJK font here: the merge itself is what is tested.
        Bake(Glyphs.Japanese, new FontFiles { Fallback = Path.Combine(AppContext.BaseDirectory, "Fonts", "Inter-Regular.ttf") });
        Assert.True(Has(TextStyle.Body, 'a'));
        unsafe { Assert.True(LaniakeaContext.Current.Fonts.BodyLarge.NativePtr == null); }
        unsafe { Assert.True(Fonts.Get(TextStyle.Body).NativePtr == Fonts.For(TextStyle.Body, 60f).NativePtr); }
    }

    [Fact]
    public void A_missing_font_file_is_reported_and_the_default_font_is_used()
    {
        Bake(Glyphs.Latin, new FontFiles { Regular = Path.Combine(_folder, "nope.ttf") });
        Assert.True(Has(TextStyle.Body, 'a'));
        Assert.Contains(Notifications.Current, text => text.Contains("nope.ttf"));
    }

    [Fact]
    public void The_apps_own_font_file_is_used_for_every_style_it_names()
    {
        var own = Path.Combine(_folder, "Own.ttf");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fonts", "Inter-SemiBold.ttf"), own);
        Bake(Glyphs.Latin, new FontFiles { Regular = own });
        Assert.True(Has(TextStyle.Title, 'a'));
        Assert.True(Has(TextStyle.Caption, 'a'));
    }

    [Fact]
    public void The_fullscreen_watch_reports_each_change_once_and_asks_windows_once_a_second()
    {
        var asked = 0;
        var fullscreen = false;
        var watch = new FullscreenWatch(() => { asked++; return fullscreen; }, pollMilliseconds: 1000);
        var changes = new List<bool>();
        watch.Changed += changes.Add;

        watch.Update(0, relevant: true);
        fullscreen = true;
        watch.Update(500, relevant: true); // too soon: not asked
        Assert.Equal(1, asked);
        watch.Update(1000, relevant: true);
        watch.Update(2000, relevant: true);
        fullscreen = false;
        watch.Update(3000, relevant: true);

        Assert.Equal([true, false], changes);
        Assert.False(watch.Active);
    }

    [Fact]
    public void Fullscreen_of_another_program_is_ignored_while_the_target_is_not_in_front()
    {
        var watch = new FullscreenWatch(() => true, pollMilliseconds: 0);
        watch.Update(0, relevant: false);
        Assert.False(watch.Active);
        watch.Update(1, relevant: true);
        Assert.True(watch.Active);
    }

    [Fact]
    public void A_missing_windows_function_counts_as_no_fullscreen()
    {
        var watch = new FullscreenWatch(() => throw new EntryPointNotFoundException(), pollMilliseconds: 0);
        watch.Update(0, relevant: true);
        Assert.False(watch.Active);
    }

    [Fact]
    public void Exclusive_fullscreen_reaches_the_app_the_log_and_a_notification()
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions { Title = "glyphs-" + Guid.NewGuid().ToString("N") });
        var events = new List<bool>();
        app.ExclusiveFullscreen += events.Add;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var fullscreen = true;
        app.Runtime!.WatchFullscreen(() => fullscreen, pollMilliseconds: 0);

        Draw(frame);
        Assert.Contains(Notifications.Current, text => text.Contains("borderless"));
        fullscreen = false;
        Draw(frame);
        app.Dispose();

        Assert.Equal([true, false], events);
        Assert.Contains(app.Log.Entries, entry => entry.Level == LogLevel.Warn && entry.Text.Contains("exclusive fullscreen"));
    }

    private static void Draw(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }
}
