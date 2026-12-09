using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>C5: ILaniakeaApp can set, watch, save and subscribe without the settings type.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class AppSurfaceTests : IDisposable
{
    private sealed class Settings : ILaniakeaAware
    {
        private ILaniakeaApp? _app;

        public void Attached(ILaniakeaApp app) => _app = app;

        [Section("Actions")]
        [Button("Enable")]
        public void Enable() => _app!.Set(nameof(Enabled), true);

        [Toggle] public bool Enabled;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-surface-{Guid.NewGuid():N}");

    public AppSurfaceTests()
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

    private LaniakeaOptions Options => new()
    {
        Title = "surface-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Click(LaniakeaFrame frame, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(frame);
        io.AddMouseButtonEvent(0, true);
        Frame(frame);
        io.AddMouseButtonEvent(0, false);
        Frame(frame);
    }

    private static Vector2 ButtonCenter()
    {
        var t = Themes.Dark;
        var window = new Vector2((1920f - t.WindowWidth) * 0.5f, (1080f - t.WindowHeight) * 0.5f);
        var cardX = window.X + t.SidebarWidth + t.WorkspacePaddingX;
        var cardY = window.Y + t.TopBarHeight + t.WorkspacePaddingTop;
        return new(cardX + t.CardPaddingX + (t.LeftColumnWidth - t.CardPaddingX * 2f) * 0.5f,
            cardY + t.CardHeaderHeight + t.RowHeight * 0.5f);
    }

    [Fact]
    public void A_button_writes_through_the_named_app_surface_and_watch_saved_and_lifecycle_work()
    {
        var options = Options;
        var settings = new Settings();
        var app = LaniakeaMenu.Create(settings, options);
        ILaniakeaApp surface = app;
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var watched = new List<object?>();
        var watch = surface.Watch("Enabled", watched.Add);
        var loaded = 0;
        var frames = 0;
        var closing = 0;
        surface.Loaded += () => loaded++;
        surface.Frame += () => frames++;
        surface.Closing += () => closing++;
        Assert.Throws<ArgumentException>(() => surface.Watch("Missing", _ => { }));
        Assert.Throws<ArgumentException>(() => surface.Set("Missing", true));

        var volume = surface.Saved("volume", 0.5f);
        volume.Value = 0.75f;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Equal(1, loaded);

        Click(frame, ButtonCenter());

        Assert.True(settings.Enabled);
        var change = Assert.Single(changes);
        Assert.Equal(("Enabled", ChangeReason.Code), (change.Name, change.Reason));
        Assert.Equal([true], watched);
        Assert.Equal(1, app.Version);
        Assert.True(frames >= 3);
        app.Dispose();
        watch.Dispose();
        Assert.Equal(1, closing);

        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!;
        Assert.True(saved["settings"]!["Enabled"]!.GetValue<bool>());
        Assert.Equal(0.75f, saved["values"]!["volume"]!.GetValue<float>());
    }
}
