using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using SharpGen.Runtime;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Laniakea.Host;
using Laniakea.Overlay;
using Laniakea.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Laniakea.Tests;

/// <summary>
/// A WARP device with no window: Laniakea UI's real DX11 renderer draws into an
/// off-screen texture, which is read back as RGBA pixels. Fonts are baked the way
/// the overlay bakes them, so text, spacing and colours are the real ones.
/// WARP is software rendering, so the same frame gives the same pixels on any
/// Windows machine (a CI runner included), independent of the GPU and its driver.
/// </summary>
internal sealed class WarpCanvas : ILaniakeaBackend, IDisposable
{
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly ID3D11Texture2D _target;
    private readonly ID3D11RenderTargetView _view;
    private readonly ID3D11Texture2D _readback;
    private readonly Dx11Renderer _renderer;
    private Action? _pendingFonts;

    public WarpCanvas(int width, int height)
    {
        Width = width;
        Height = height;
        D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.None,
            [FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
            out ID3D11Device device, out ID3D11DeviceContext context).CheckError();
        _device = device;
        _context = context;
        _target = _device.CreateTexture2D(new Texture2DDescription(Format.R8G8B8A8_UNorm, width, height, 1, 1, BindFlags.RenderTarget));
        _view = _device.CreateRenderTargetView(_target);
        _readback = _device.CreateTexture2D(new Texture2DDescription(Format.R8G8B8A8_UNorm, width, height, 1, 1,
            BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        _renderer = new Dx11Renderer(_device, _context);
    }

    internal void UnbindRenderTarget() => _context.UnsetRenderTargets();

    public int Width { get; }

    public int Height { get; }

    public float DpiScale { get; set; } = 1f;

    public int Closes { get; private set; }

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => _renderer.CreateTexture(rgba, width, height);

    public void DestroyTexture(IntPtr texture) => _renderer.DestroyTexture(texture);

    public bool RebuildFonts(Action addFonts)
    {
        if (_pendingFonts is not null) return false;
        _pendingFonts = addFonts;
        return true;
    }

    public void Close() => Closes++;

    /// <summary>Before ImGui.NewFrame, like the overlay: a font rebuild that was asked for happens here.</summary>
    public unsafe void BeforeFrame()
    {
        if (_pendingFonts is not { } addFonts) return;
        _pendingFonts = null;
        var io = ImGui.GetIO();
        io.Fonts.Clear();
        io.NativePtr->FontDefault = null;
        addFonts();
        _renderer.UploadFonts();
    }

    /// <summary>Draws ImGui's last draw data over <paramref name="background"/> and returns the pixels, RGBA, rows top to bottom.</summary>
    public unsafe byte[] Render(Vector4 background)
    {
        _context.OMSetRenderTargets(_view);
        _context.ClearRenderTargetView(_view, new Color4(background.X, background.Y, background.Z, background.W));
        _renderer.Render(ImGui.GetDrawData(), _view);
        _context.CopyResource(_readback, _target);

        var pixels = new byte[Width * Height * 4];
        var map = _context.Map(_readback, 0, MapMode.Read);
        try
        {
            var source = (byte*)map.DataPointer;
            for (var y = 0; y < Height; y++)
                new ReadOnlySpan<byte>(source + y * (long)map.RowPitch, Width * 4).CopyTo(pixels.AsSpan(y * Width * 4, Width * 4));
        }
        finally
        {
            _context.Unmap(_readback, 0);
        }

        return pixels;
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _readback.Dispose();
        _view.Dispose();
        _target.Dispose();
        _context.ClearState();
        _context.Flush();
        _context.Dispose();
        _device.Dispose();
    }
}

/// <summary>
/// Visual regression: the sample menu is rendered with the real renderer (WARP,
/// no window) and compared pixel by pixel with the reviewed pictures in
/// <c>tests/Laniakea.Tests/Visuals</c>. A change that moves spacing, cuts off
/// text, changes a colour, misplaces a control or drops a HUD panel fails here,
/// with the new picture and a diff written to <c>TestResults/visual</c>.
/// <para>To accept an intended change: look at the pictures in TestResults/visual,
/// then run <c>.\run-windows-e2e.ps1 -UpdateVisuals</c> (sets
/// <see cref="UpdateSwitch"/>=1) and commit the new baselines with the change.</para>
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.GPU)]
[Trait(TestCategories.Name, TestCategories.Visual)]
public sealed class VisualRegressionTests : IDisposable
{
    /// <summary>Set to 1 to write the current pictures as the new baselines instead of comparing.</summary>
    public const string UpdateSwitch = "LANIAKEA_UPDATE_VISUALS";

    private const int Width = 1920, Height = 1080;

    // A channel may differ by this much (anti-aliasing and rounding); more counts as a changed pixel.
    private const int ChannelTolerance = 24;

    // This share of changed pixels is allowed: about a word of text, never a moved control.
    private const double PixelTolerance = 0.0005;

    // An opaque, dark background like a game behind the overlay, so see-through parts are compared too.
    private static readonly Vector4 Background = new(0.08f, 0.09f, 0.11f, 1f);

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-visual-{Guid.NewGuid():N}");

    public VisualRegressionTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(Width, Height);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Laniakea.slnx"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("Laniakea.slnx was not found above the test binaries.");
    }

    private static string BaselineFolder => Path.Combine(RepositoryRoot(), "tests", "Laniakea.Tests", "Visuals");

    private static string OutputFolder => Path.Combine(RepositoryRoot(), "TestResults", "visual");

    private static WarpCanvas? TryCanvas(int width = Width, int height = Height)
    {
        ImGui.GetIO().DisplaySize = new Vector2(width, height);
        try
        {
            return new WarpCanvas(width, height);
        }
        catch (Exception error) when (error is SharpGenException or COMException or DllNotFoundException)
        {
            Assert.Skip($"WARP/DX11 is unavailable: {error.Message}");
            return null;
        }
    }

    private LaniakeaApp<global::Settings> SampleMenu(WarpCanvas canvas, out LaniakeaFrame frame)
    {
        var app = LaniakeaMenu.Create(new global::Settings(), new LaniakeaOptions
        {
            Title = "Laniakea Visual", // drawn in the sidebar: it must be the same on every run
            SingleInstance = false,
            Theme = SampleTheme.Value,
            ConfigsFolder = _folder,
            ConfigsPage = true,
            ThemePage = true,
            AutoSave = false,
            ErrorDialog = ErrorDialog.Never,
        });
        frame = app.Attach(canvas);
        return app;
    }

    // Enough frames at a fixed 1/60 s for every animation (page fade, hover glow, slide) to settle.
    private static byte[] Settle(WarpCanvas canvas, LaniakeaFrame frame, int frames = 90)
    {
        for (var i = 0; i < frames; i++)
        {
            canvas.BeforeFrame();
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        return canvas.Render(Background);
    }

    public sealed class Localized
    {
        [Page("Gameplay")][Section("Player")]
        [Toggle] public bool Speed = true;
        [Toggle(OptionsOf = nameof(Speed))] public bool Advanced;
        [Slider(0, 100)] public int Strength = 75;
        [Date] public DateOnly Date = new(2026, 12, 15);
    }

    [Fact]
    public void Language_switch_preserves_controls_search_and_data_in_the_rendered_menu()
    {
        using var canvas = TryCanvas(1440, 1080);
        if (canvas is null) return;
        using var app = LaniakeaMenu.Create(new Localized(), new LaniakeaOptions
        {
            Title = "Laniakea Review", AutoSave = true, DataDirectory = _folder,
            ConfigsPage = true, ThemePage = true, ErrorDialog = ErrorDialog.Never,
        });
        var frame = app.Attach(canvas);
        Settle(canvas, frame, 5);
        var index = new Model.SearchIndex(app.Setup.Model, app.Setup.Context);
        Assert.Empty(index.Find("Stärke"));
        var asked = new HashSet<string>();
        app.Translate = key =>
        {
            asked.Add(key);
            return key switch
            {
                "@culture" => "de-DE", "Speed" => "Bewegungsgeschwindigkeit",
                "Strength" => "Stärke", "Advanced" => "Erweitert", "Gameplay" => "Spielablauf",
                "Player" => "Spieler", "Reset" => "Zurücksetzen", "Confirm" => "Bestätigen",
                "Jump to..." => "Suchen...", "No file yet" => "Noch keine Datei", "Saved" => "Gespeichert", "Configs" => "Konfigurationen",
                "Theme" => "Design", "Unload" => "Beenden", "Settings" => "Einstellungen", "Date" => "Datum",
                _ => null,
            };
        };
        var pixels = Settle(canvas, frame);
        Directory.CreateDirectory(OutputFolder);
        Save(Path.Combine(OutputFolder, "localized.actual.png"), pixels, 1440, 1080);
        Assert.Null(app.Error);
        Assert.Contains("Player", asked);
        Assert.DoesNotContain("PLAYER", asked);
        Assert.DoesNotContain("settings.json", asked);
        Assert.DoesNotContain("75", asked);
        Assert.DoesNotContain("15 Dec 2026", asked);
        Assert.Equal("Spielablauf · Spieler", Assert.Single(index.Find("Stärke")).Location(app.Setup.Context));
        Assert.Single(index.Find("Erweitert"));
        var reset = Painter.Measure(TextStyle.Caption, "Reset").X;
        Assert.True(Layout.Footer.ResetWidth(290, reset, 0, false) > reset);
        Assert.True(Painter.Measure(TextStyle.Body, "Speed").X + 24 < 544 - Themes.Dark.ControlWidth - 6);
        // Use the physical coordinates of this 100% layout to click the actual
        // translated cog. Also try a much longer label that needs ellipsis.
        var theme = Themes.Dark;
        var left = app.Runtime!.Menu.ScreenBounds.X + theme.SidebarWidth + theme.WorkspacePaddingX + theme.CardPaddingX;
        var top = app.Runtime.Menu.ScreenBounds.Y + theme.TopBarHeight + theme.WorkspacePaddingTop + theme.CardHeaderHeight;
        var row = app.Setup.Model.RowsOf("Speed")[0];
        void Click(float x)
        {
            var io = ImGui.GetIO();
            io.AddMousePosEvent(x, top + theme.RowHeight / 2);
            Settle(canvas, frame, 1);
            io.AddMouseButtonEvent(0, true);
            Settle(canvas, frame, 1);
            io.AddMouseButtonEvent(0, false);
            Settle(canvas, frame, 1);
        }
        Click(left + Painter.Measure(TextStyle.Body, "Speed").X + 15);
        Assert.True(row.Expanded);
        app.Translate = text => text == "Speed" ? new string('W', 100) : null;
        Settle(canvas, frame, 2);
        var width = theme.WindowWidth - theme.SidebarWidth - 2 * (theme.WorkspacePaddingX + theme.CardPaddingX);
        Click(left + width - theme.ControlWidth - 6 - 9);
        Assert.False(row.Expanded);
        app.Translate = null;
        Settle(canvas, frame, 2);
        Assert.Empty(index.Find("Stärke"));
        Assert.Single(index.Find("Strength"), result => result.Row?.Member?.Name == nameof(Localized.Strength));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3840, 2160)]
    public void Keyboard_search_opens_translated_suboptions_across_live_language_changes(int width, int height)
    {
        using var canvas = TryCanvas(width, height);
        if (canvas is null) return;
        var options = new LaniakeaOptions
        {
            Title = "Search matrix", SingleInstance = false, Glyphs = Glyphs.Cyrillic,
            AutoSave = true, DataDirectory = _folder, ErrorDialog = ErrorDialog.Never,
        };
        var io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        using var app = LaniakeaMenu.Create(new Localized(), options);
        var frame = app.Attach(canvas);
        void Draw(int count = 1)
        {
            for (var i = 0; i < count; i++)
            {
                canvas.BeforeFrame();
                ImGui.NewFrame();
                frame.Draw();
                ImGui.Render();
                Assert.Null(app.Error);
            }
        }
        Draw(5);
        var parent = app.Setup.Model.RowsOf("Speed")[0];
        foreach (var label in new[] { "Advanced", "Erweitert", "Дополнительно", "Advanced" })
        {
            parent.Expanded = false;
            app.Translate = label == "Advanced" ? null : text => text switch
            {
                "Advanced" => label, "Speed" => new string('W', 90), _ => null,
            };
            Draw(2);
            io.AddKeyEvent(ImGuiKey.ModCtrl, true);
            io.AddKeyEvent(ImGuiKey.K, true);
            Draw();
            io.AddKeyEvent(ImGuiKey.K, false);
            io.AddKeyEvent(ImGuiKey.ModCtrl, false);
            Draw(2);
            io.AddInputCharactersUTF8(label);
            Draw(2);
            io.AddKeyEvent(ImGuiKey.Enter, true);
            Draw();
            io.AddKeyEvent(ImGuiKey.Enter, false);
            Draw(2);
            Assert.True(parent.Expanded, $"Failed to open {label} at {height}p");
            app.Set(s => s.Advanced, true);
            Draw();
            Assert.True(app.Snapshot().Advanced);
            app.Runtime!.Interaction.ResetRequested = app.Setup.Model.RowsOf("Advanced")[0];
            Draw();
            Assert.False(app.Snapshot().Advanced);
        }
        app.Dispose();
        using var loaded = LaniakeaMenu.Create(new Localized { Advanced = true }, options);
        loaded.SettingsStore.Load();
        Assert.False(loaded.Settings.Advanced);
    }

    public static TheoryData<string> Pages => ["Aimbot", "Players", "Radar", "Movement", "Theme"];

    [Theory]
    [MemberData(nameof(Pages))]
    public void A_sample_page_looks_like_its_baseline(string page)
    {
        using var canvas = TryCanvas();
        if (canvas is null) return;
        using var app = SampleMenu(canvas, out var frame);
        app.ShowPage(page);
        Notifications.Clear();
        var pixels = Settle(canvas, frame);
        Compare("sample-" + Slug(page), pixels);
    }

    [Fact]
    public void The_sample_menu_at_125_percent_looks_like_its_baseline()
    {
        using var canvas = TryCanvas();
        if (canvas is null) return;
        using var app = SampleMenu(canvas, out var frame);
        app.ShowPage("Aimbot");
        Settle(canvas, frame, 5);
        app.Setup.Pages!.Scale = 125; // the Theme page's scale: fonts are baked again, the layout grows
        Notifications.Clear();
        var pixels = Settle(canvas, frame, 120);
        Compare("sample-aimbot-125", pixels);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(125)]
    [InlineData(150)]
    public void The_sample_menu_at_1440p_fits_and_exports_a_native_resolution_capture(int dpi)
    {
        using var canvas = TryCanvas(2560, 1440);
        if (canvas is null) return;
        canvas.DpiScale = dpi / 100f;
        using var app = SampleMenu(canvas, out var frame);
        app.ShowPage("Aimbot");
        Notifications.Clear();
        Settle(canvas, frame, 5);
        // The font rebuild debounce uses wall time, independent of simulated frames.
        Thread.Sleep(350);
        var pixels = Settle(canvas, frame, 120);
        var runtime = app.Runtime!;
        Assert.Equal(MathF.Max(1440f / 1080f, canvas.DpiScale), runtime.Menu.Scale, 3);
        Assert.Equal(runtime.Menu.Scale, runtime.Context.Fonts.Scale, 3);
        var bounds = app.Runtime!.Menu.ScreenBounds;
        Directory.CreateDirectory(OutputFolder);
        var name = $"sample-aimbot-1440p-{dpi}";
        Save(Path.Combine(OutputFolder, name + ".actual.png"), pixels, 2560, 1440);
        if (File.Exists(Path.Combine(BaselineFolder, name + ".png")) || Environment.GetEnvironmentVariable(UpdateSwitch) == "1")
            Compare(name, pixels, 2560, 1440);
        frame.CompleteFrame();
        AssertNativeCaption(canvas, runtime.Menu.Scale);
        Assert.Null(app.Error);
        Assert.True(bounds.X >= 0 && bounds.Y >= 0 && bounds.Right <= 2560 && bounds.Bottom <= 1440);
        Assert.Contains(pixels.Where((_, i) => i % 4 != 3), value => value > 60);
    }

    [Fact]
    public void The_sample_menu_on_a_720p_screen_is_whole_and_looks_like_its_baseline()
    {
        // At 720p the menu is drawn at two thirds: its 100 % layout reaches past the
        // screen's right edge although the scaled menu fits. That part used to be cut off.
        using var canvas = TryCanvas(1280, 720);
        if (canvas is null) return;
        using var app = SampleMenu(canvas, out var frame);
        app.ShowPage("Aimbot");
        Notifications.Clear();
        var pixels = Settle(canvas, frame);

        // The window's right edge column is drawn (the close button sits there), not cut off at the clip.
        var bounds = app.Runtime!.Menu.ScreenBounds;
        Assert.True(bounds.Right <= 1280 && bounds.Bottom <= 720, $"The menu is off screen: {bounds}.");
        var x = (int)bounds.Right - 6;
        var lit = 0;
        for (var y = (int)bounds.Y; y < (int)bounds.Bottom; y++)
        {
            var i = (y * 1280 + x) * 4;
            if (Math.Abs(pixels[i] - BackgroundByte(Background.X)) + Math.Abs(pixels[i + 1] - BackgroundByte(Background.Y)) + Math.Abs(pixels[i + 2] - BackgroundByte(Background.Z)) > 12) lit++;
        }

        Assert.True(lit > (bounds.Bottom - bounds.Y) * 0.5f, $"Only {lit} pixels of the menu's right edge were drawn: it is cut off.");
        Compare("sample-aimbot-720p", pixels, 1280, 720);
    }

    // Compare the scaled painter to the same atlas drawn at native size, in one readback.
    private static void AssertNativeCaption(WarpCanvas canvas, float scale)
    {
        const string text = "Menu 1440p Ag 012345";
        canvas.BeforeFrame();
        ImGui.NewFrame();
        var list = ImGui.GetForegroundDrawList();
        var font = Fonts.Get(TextStyle.Caption);
        UiScale.Begin(new Vector2(100), scale);
        try
        {
            UiScale.Track(list);
            var box = new Laniakea.Rendering.Rect(101, 101, 450, Fonts.LayoutSize(font));
            new Painter(list).Literal(TextStyle.Caption, box, text, Vector4.One);
        }
        finally { UiScale.End(); }
        var reference = new Vector2(MathF.Round(100 + scale)) + new Vector2(0, 80);
        list.AddText(font, font.FontSize, reference, uint.MaxValue, text);
        ImGui.Render();
        var image = canvas.Render(Background);
        long error = 0, signal = 0;
        for (var y = 96; y < 160; y++)
        for (var x = 96; x < 620; x++)
        {
            var i = (y * 2560 + x) * 4;
            var expected = image[i + 80 * 2560 * 4];
            signal += Math.Abs(expected - BackgroundByte(Background.X));
            error += Math.Abs(image[i] - expected);
        }
        Assert.True(signal > 2000, "Native caption is missing.");
        Assert.True(error < signal * 0.02, $"Caption pixel error {error} against signal {signal}.");
    }

    private static int BackgroundByte(float channel) => (int)MathF.Round(channel * 255f);

    [Fact]
    public void Hidden_menu_with_a_notification_looks_like_its_baseline()
    {
        using var canvas = TryCanvas();
        if (canvas is null) return;
        using var app = SampleMenu(canvas, out var frame);
        Settle(canvas, frame, 5);
        app.Visible = false;
        Notifications.Clear();
        LaniakeaMenu.Notify("Visual regression notice");
        // Notifications slide in on the wall clock, not on ImGui's frame time:
        // wait until the slide is over and well before the fade-out starts.
        Settle(canvas, frame, 10);
        Thread.Sleep(800);
        var pixels = Settle(canvas, frame, 10);
        Compare("hidden-notification", pixels);
    }

    [Fact]
    public void The_comparison_catches_a_moved_control_and_a_changed_colour()
    {
        // The comparison itself: a 1-pixel anti-aliasing wobble passes, a moved block and a recoloured one fail.
        var baseline = new byte[64 * 64 * 4];
        Fill(baseline, 64, 10, 10, 20, 20, 200);
        var wobble = (byte[])baseline.Clone();
        wobble[(10 * 64 + 10) * 4] = 210;
        Assert.Equal(0, Difference(baseline, wobble, 64, 64, out _));

        var moved = new byte[64 * 64 * 4];
        Fill(moved, 64, 14, 10, 20, 20, 200);
        Assert.True(Difference(baseline, moved, 64, 64, out _) > 64 * 64 * PixelTolerance);

        var recoloured = new byte[64 * 64 * 4];
        Fill(recoloured, 64, 10, 10, 20, 20, 120);
        Assert.Equal(400, Difference(baseline, recoloured, 64, 64, out _));
    }

    private static void Fill(byte[] pixels, int width, int x0, int y0, int w, int h, byte red)
    {
        for (var y = y0; y < y0 + h; y++)
            for (var x = x0; x < x0 + w; x++)
            {
                var i = (y * width + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (red, 40, 40, 255);
            }
    }

    private static string Slug(string page) => page.ToLowerInvariant().Replace(' ', '-').Replace("&", "and");

    // The number of pixels where some channel differs by more than ChannelTolerance, and a picture of where.
    private static int Difference(byte[] expected, byte[] actual, int width, int height, out byte[] diff)
    {
        diff = new byte[width * height * 4];
        var changed = 0;
        for (var i = 0; i < expected.Length; i += 4)
        {
            var delta = Math.Max(Math.Max(Math.Abs(expected[i] - actual[i]), Math.Abs(expected[i + 1] - actual[i + 1])),
                Math.Max(Math.Abs(expected[i + 2] - actual[i + 2]), Math.Abs(expected[i + 3] - actual[i + 3])));
            if (delta > ChannelTolerance)
            {
                changed++;
                (diff[i], diff[i + 1], diff[i + 2], diff[i + 3]) = ((byte)255, (byte)0, (byte)255, (byte)255);
            }
            else
            {
                // The unchanged picture, faded, so the magenta stands out.
                (diff[i], diff[i + 1], diff[i + 2], diff[i + 3]) = ((byte)(actual[i] / 4), (byte)(actual[i + 1] / 4), (byte)(actual[i + 2] / 4), (byte)255);
            }
        }

        return changed;
    }

    private static void Compare(string name, byte[] actual, int width = Width, int height = Height)
    {
        Assert.Contains(actual.Where((_, i) => i % 4 != 3), value => value > 60); // the menu drew something brighter than the background

        var baselinePath = Path.Combine(BaselineFolder, name + ".png");
        Directory.CreateDirectory(OutputFolder);
        var actualPath = Path.Combine(OutputFolder, name + ".actual.png");
        Save(actualPath, actual, width, height);

        if (Environment.GetEnvironmentVariable(UpdateSwitch) == "1")
        {
            Directory.CreateDirectory(BaselineFolder);
            Save(baselinePath, actual, width, height);
            return;
        }

        if (!File.Exists(baselinePath))
        {
            Assert.Skip($"No baseline for \"{name}\" yet. Check {actualPath}, then run .\\run-windows-e2e.ps1 -UpdateVisuals and commit tests/Laniakea.Tests/Visuals.");
            return;
        }

        using var image = Image.Load<Rgba32>(baselinePath);
        Assert.True(image.Width == width && image.Height == height,
            $"The baseline {name}.png is {image.Width} × {image.Height}, the test draws {width} × {height}.");
        var expected = new byte[width * height * 4];
        image.CopyPixelDataTo(expected);

        var changed = Difference(expected, actual, width, height, out var diff);
        var allowed = (int)(width * height * PixelTolerance);
        if (changed <= allowed) return;

        var diffPath = Path.Combine(OutputFolder, name + ".diff.png");
        Save(diffPath, diff, width, height);
        Assert.Fail($"\"{name}\" changed: {changed} pixels differ (up to {allowed} allowed). " +
            $"New picture: {actualPath}; changed pixels in magenta: {diffPath}. " +
            "If the change is intended, run .\\run-windows-e2e.ps1 -UpdateVisuals and commit the new baseline.");
    }

    private static void Save(string path, byte[] rgba, int width, int height)
    {
        using var image = Image.LoadPixelData<Rgba32>(rgba, width, height);
        image.SaveAsPng(path);
    }
}
