using System.Collections.Concurrent;
using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

/// <summary>The menu follows Windows' monitor scaling, and its text can be translated.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class DpiAndTextTests : IDisposable
{
    public sealed class Sample
    {
        [Slider(0, 1000)] public float Fov = 90;
    }

    private sealed class ScaledBackend(float dpi) : ILaniakeaBackend
    {
        private readonly FakeBackend _inner = new();
        public float Dpi = dpi;
        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => _inner.CreateTexture(rgba, width, height);
        public void DestroyTexture(IntPtr texture) => _inner.DestroyTexture(texture);
        public bool RebuildFonts(Action addFonts) => _inner.RebuildFonts(addFonts);
        public float DpiScale => Dpi;
        public void Close() => _inner.Close();
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-dpi-{Guid.NewGuid():N}");

    public DpiAndTextTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private LaniakeaOptions Options(Func<string, string?>? translate = null) => new()
    {
        Title = "dpi-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        ConfigsPage = true,
        ThemePage = true,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        ErrorDialog = ErrorDialog.Never,
        Translate = translate,
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Theory]
    [InlineData(1080f, 1.25f, 1.25f)] // 1080p laptop at 125 %: Windows' scale wins
    [InlineData(1440f, 1f, 1.3333f)]  // 1440p at 100 %: unchanged
    [InlineData(2160f, 1.5f, 2f)]     // 4K at 150 %: unchanged
    [InlineData(1080f, 0f, 1f)]       // no DPI known
    [InlineData(1080f, float.NaN, 1f)]
    [InlineData(1080f, 10f, 4f)]      // nonsense is capped
    [InlineData(720f, 1f, 0.6667f)]   // 720p at 100 %: smaller, as before
    public void The_screen_factor_is_the_larger_of_resolution_and_dpi(float height, float dpi, float expected) =>
        Assert.Equal(expected, MenuWindow.ScreenFactor(new Vector2(1920, height), dpi), 3);

    [Fact]
    public void The_menu_grows_when_the_backend_reports_a_higher_dpi()
    {
        var backend = new ScaledBackend(1f);
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        Frame(frame);
        var before = app.Runtime!.Menu.Scale;
        backend.Dpi = 1.5f;
        Frame(frame);
        Assert.Equal(before * 1.5f, app.Runtime!.Menu.Scale, 3);
    }

    [Fact]
    public void Built_in_text_goes_through_Translate_and_is_measured_translated()
    {
        var asked = new ConcurrentBag<string>();
        using var app = LaniakeaMenu.Create(new Sample(), Options(text =>
        {
            asked.Add(text);
            return text == "Configs" ? "Konfigurationen und mehr" : null;
        }));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Contains("Configs", asked);
        Assert.Contains("Fov", asked); // your own labels too
        Assert.Equal(Painter.Measure(TextStyle.Body, "Konfigurationen und mehr"), Painter.Measure(TextStyle.Body, "Configs"));
    }

    [Fact]
    public void Translate_works_without_the_Configs_and_Theme_pages()
    {
        var asked = new ConcurrentBag<string>();
        var options = new LaniakeaOptions
        {
            Title = "dpi-" + Guid.NewGuid().ToString("N"),
            ErrorDialog = ErrorDialog.Never,
            Translate = text => { asked.Add(text); return null; },
        };
        using var app = LaniakeaMenu.Create(new Sample(), options);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Contains("Fov", asked);
    }

    [Fact]
    public void A_translation_that_throws_keeps_the_text_and_each_text_is_asked_once()
    {
        var calls = 0;
        var context = new LaniakeaContext { Translate = text => { calls++; throw new InvalidOperationException(text); } };
        Assert.Equal("Save", context.Tr("Save"));
        Assert.Equal("Save", context.Tr("Save"));
        Assert.Equal(1, calls);
        Assert.Equal("", context.Tr(""));
        context.Translate = text => text.ToUpperInvariant();
        Assert.Equal("SAVE", context.Tr("Save"));
    }

    [Fact]
    public void Changing_the_translator_inside_a_callback_does_not_cache_the_old_result()
    {
        var context = new LaniakeaContext();
        context.Translate = _ =>
        {
            context.Translate = text => "new:" + text;
            return "old";
        };

        Assert.Equal("old", context.Tr("Save"));
        Assert.Equal("new:Save", context.Tr("Save"));
    }

    [Fact]
    public void Setting_a_translator_does_not_wait_for_a_running_translation_callback()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var context = new LaniakeaContext();
        context.Translate = _ =>
        {
            entered.Set();
            release.Wait();
            return "old";
        };

        string? translated = null;
        var translator = new Thread(() => translated = context.Tr("Save")) { IsBackground = true };
        translator.Start();
        Assert.True(entered.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        using var changed = new ManualResetEventSlim();
        var setter = new Thread(() =>
        {
            context.Translate = text => "new:" + text;
            changed.Set();
        }) { IsBackground = true };
        setter.Start();
        try
        {
            Assert.True(changed.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken),
                "Setting Translate blocked behind a running translation callback.");
        }
        finally
        {
            release.Set();
            Assert.True(translator.Join(TimeSpan.FromSeconds(5)));
            Assert.True(setter.Join(TimeSpan.FromSeconds(5)));
        }

        Assert.Equal("old", translated);
        Assert.Equal("new:Save", context.Tr("Save"));
    }
}
