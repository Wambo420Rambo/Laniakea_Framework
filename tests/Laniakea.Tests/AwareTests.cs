using System.Numerics;
using ImGuiNET;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Settings get the app (ILaniakeaAware); button presses are reported first and can be handled.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class AwareTests : IDisposable
{
    public sealed class Aim : ILaniakeaAware
    {
        public ILaniakeaApp? App;
        public int Calls;
        [Toggle] public bool Enabled;
        [Button] public void Reset() => Calls++;
        public void Attached(ILaniakeaApp app) => App = app;
    }

    public sealed class Settings : ILaniakeaAware
    {
        public readonly List<ILaniakeaApp> Apps = [];
        public int Wipes;
        [Toggle] public bool On;
        [Section("Aim")] public Aim Aim = new();
        [Button("Wipe all")] public void Wipe() => Wipes++;
        public void Attached(ILaniakeaApp app) => Apps.Add(app);
    }

    public sealed class Plain
    {
        public int Runs;
        [Button] public void Go() => Runs++;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-aware-{Guid.NewGuid():N}");

    public AwareTests()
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

    private LaniakeaApp<T> App<T>(T settings) where T : class => LaniakeaMenu.Create(settings, new LaniakeaOptions
    {
        Title = "aware-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    });

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Press(object target, string method, string caption) =>
        ButtonControl.Run(caption, new MemberBinding(target, target.GetType().GetMethod(method)!));

    [Fact]
    public void Settings_and_nested_cards_get_the_app_once_before_frame_handlers()
    {
        var settings = new Settings();
        var app = App(settings);
        var attachedBeforeFrame = false;
        app.Frame += () => attachedBeforeFrame |= settings.Apps.Count == 1;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Assert.Empty(settings.Apps); // not while attaching: on the menu thread, at the first frame

        Frame(frame);
        Frame(frame);
        Assert.Equal([app], settings.Apps);
        Assert.Same(app, settings.Aim.App);
        Assert.True(attachedBeforeFrame);
        app.Dispose();
    }

    [Fact]
    public void A_press_is_reported_before_the_method_runs()
    {
        var settings = new Settings();
        var app = App(settings);
        var seen = new List<(string, string, int)>();
        app.ButtonPressed += press => seen.Add((press.Name, press.Label, settings.Wipes));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Press(settings, nameof(Settings.Wipe), "Wipe all");
        Assert.Equal([("Wipe", "Wipe all", 0)], seen);
        Assert.Equal(1, settings.Wipes);
        app.Dispose();
    }

    [Fact]
    public void A_nested_button_is_named_with_its_card()
    {
        var settings = new Settings();
        var app = App(settings);
        string? name = null;
        app.ButtonPressed += press => name = press.Name;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        var row = Assert.Single(NestedButtons(settings));
        ButtonControl.Run("Reset", row);
        Assert.Equal("Aim.Reset", name);
        Assert.Equal(1, settings.Aim.Calls);
        app.Dispose();
    }

    private static IEnumerable<MemberBinding> NestedButtons(Settings settings)
    {
        var owner = new MemberBinding(settings, typeof(Settings).GetField(nameof(Settings.Aim))!);
        yield return new MemberBinding(settings.Aim, typeof(Aim).GetMethod(nameof(Aim.Reset))!, owner, "Aim.");
    }

    [Fact]
    public void A_handled_press_skips_the_method()
    {
        var settings = new Plain();
        var app = App(settings);
        app.ButtonPressed += press => press.Handled = true;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Press(settings, nameof(Plain.Go), "Go");
        Assert.Equal(0, settings.Runs);
        app.Dispose();
    }

    [Fact]
    public void A_throwing_handler_is_reported_like_a_throwing_button()
    {
        var settings = new Plain();
        using var app = App(settings);
        app.ButtonPressed += _ => throw new InvalidOperationException("nope");
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Press(settings, nameof(Plain.Go), "Go"); // no exception escapes: a notification says it failed
        Assert.Equal(0, settings.Runs);
        app.Dispose();
    }
}
