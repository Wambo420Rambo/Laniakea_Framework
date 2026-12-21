using System.IO.Pipes;
using System.Numerics;
using System.Text;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The game changes settings (link.Set), and changes can be undone.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class BridgeTwoWayTests : IDisposable
{
    public enum Mode { Near, Far }

    public sealed class Settings
    {
        [Slider(0, 100)] public float Fov = 50;
        [Toggle] public bool Esp;
        [Dropdown] public Mode Range;
        [Toggle, NotShared] public bool Secret;
        [Slider(1, 10, EnableIf = nameof(Esp))] public float Smooth = 5;
        [Button("Go")] public void Go() { }
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-twoway-{Guid.NewGuid():N}");
    private readonly string _name = "twoway-" + Guid.NewGuid().ToString("N")[..12];
    private readonly List<IDisposable> _cleanup = [];

    public BridgeTwoWayTests()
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
        foreach (var item in Enumerable.Reverse(_cleanup)) item.Dispose();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void The_game_changes_a_setting_and_gets_the_menus_value_back()
    {
        var (app, frame, _) = Menu();
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var link = Link();
        UntilLink(() => link.Connected, frame, link);

        link.Set("Fov", 500f); // kept in range by the menu
        link.Set("Esp", true);
        link.Set("Range", Mode.Far);
        UntilLink(() => link.Get("Fov", 0f) == 100f && link.Get("Esp", false) && link.Get("Range", Mode.Near) == Mode.Far, frame, link);

        Assert.Equal(100f, app.Settings.Fov);
        Assert.True(app.Settings.Esp);
        Assert.Equal(Mode.Far, app.Settings.Range);
        Assert.All(changes, change => Assert.Equal(ChangeReason.Game, change.Reason));
        Assert.Equal(0, app.Setup.Changes.History.Count); // not the user's edit, so not in Ctrl+Z
    }

    [Fact]
    public void A_change_the_menu_cant_take_is_refused_and_the_game_is_told_why()
    {
        var (app, frame, _) = Menu();
        var link = Link(out var logged);
        UntilLink(() => link.Connected, frame, link);

        link.Set("Fvo", 1f);
        link.Set("Esp", "maybe");
        link.Set("Secret", true); // [NotShared]: the game doesn't see it, so it can't set it
        UntilLink(() => logged.Count(line => line.Contains("refused")) == 3, frame, link);

        Assert.Contains(logged, line => line.Contains("Set(\"Fvo\")") && line.Contains("no setting"));
        Assert.Contains(logged, line => line.Contains("Set(\"Esp\")") && line.Contains("\"maybe\" isn't a bool"));
        Assert.False(app.Settings.Secret);
        Assert.Contains(app.Log.Entries, entry => entry.Text.Contains("asked to set \"Fvo\""));
    }

    // What the menu shows as locked, the game can't change either.
    [Fact]
    public void A_setting_locked_by_EnableIf_is_refused_until_the_menu_unlocks_it()
    {
        var (app, frame, _) = Menu();
        var link = Link(out var logged);
        UntilLink(() => link.Connected, frame, link);

        link.Set("Smooth", 9f);   // Esp is off, so Smooth is greyed out
        UntilLink(() => logged.Any(line => line.Contains("refused") && line.Contains("locked")), frame, link);
        Assert.Equal(5f, app.Settings.Smooth);
        Assert.Contains(app.Log.Entries, entry => entry.Level == LogLevel.Warn && entry.Text.Contains("\"Smooth\"") && entry.Text.Contains("locked"));

        app.Set(s => s.Esp, true);
        link.Set("Smooth", 9f);
        UntilLink(() => link.Get("Smooth", 0f) == 9f, frame, link);
        Assert.Equal(9f, app.Settings.Smooth);
    }

    [Fact]
    public void A_menu_that_turned_game_changes_off_refuses_them()
    {
        var (app, frame, bridge) = Menu();
        bridge.AllowGameChanges = false;
        var link = Link(out var logged);
        UntilLink(() => link.Connected, frame, link);

        link.Set("Fov", 10f);
        UntilLink(() => logged.Any(line => line.Contains("AllowGameChanges")), frame, link);
        Assert.Equal(50f, app.Settings.Fov);
    }

    [Fact]
    public void A_button_handler_stops_when_its_registration_is_disposed()
    {
        var (app, frame, bridge) = Menu();
        var link = Link();
        var presses = 0;
        var registration = link.On("Go", () => presses++);
        UntilLink(() => link.Connected, frame, link);

        bridge.Pressed("Go");
        UntilLink(() => presses == 1, frame, link);
        registration.Dispose();
        registration.Dispose(); // twice is fine
        bridge.Pressed("Go");
        for (var i = 0; i < 20; i++)
        {
            Frame(frame);
            link.Poll();
            Thread.Sleep(5);
        }

        Assert.Equal(1, presses);
    }

    public sealed class KeySettings
    {
        [Keybind] public Bind Trigger = new(Key.Mouse4, BindMode.Toggle);
    }

    // Audit N12: the game sets a keybind as "Key:Mode" text or as a LinkBind.
    [Fact]
    public void The_game_sets_a_keybind_as_text_or_as_a_LinkBind()
    {
        var (app, frame, _) = Menu(new KeySettings());
        var link = Link(out var logged);
        UntilLink(() => link.Connected, frame, link);

        link.Set("Trigger", "F:Hold");
        UntilLink(() => link.GetBind("Trigger").Key == "F" || logged.Any(line => line.Contains("refused")), frame, link);
        Assert.Equal((Key.F, BindMode.Hold), (app.Settings.Trigger.Key, app.Settings.Trigger.Mode));

        link.Set("Trigger", new LinkBind("G", LinkBindMode.Toggle));
        UntilLink(() => link.GetBind("Trigger").Key == "G" || logged.Any(line => line.Contains("refused")), frame, link);
        Assert.Equal((Key.G, BindMode.Toggle), (app.Settings.Trigger.Key, app.Settings.Trigger.Mode));
        Assert.Equal(LinkBindMode.Toggle, link.GetBind("Trigger").Mode);
    }

    // ---- Helpers ----------------------------------------------------------

    private (LaniakeaApp<Settings> App, LaniakeaFrame Frame, LaniakeaBridge Bridge) Menu() => Menu(new Settings());

    private (LaniakeaApp<T> App, LaniakeaFrame Frame, LaniakeaBridge Bridge) Menu<T>(T settings) where T : class
    {
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "twoway-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var bridge = app.OpenBridge(_name);
        bridge.CloseWhenGameExits = false;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        _cleanup.Add(app);
        return (app, frame, bridge);
    }

    private LaniakeaLink Link() => Link(out _);

    private LaniakeaLink Link(out List<string> logged)
    {
        var link = LaniakeaLink.Connect(_name);
        _cleanup.Add(link);
        var lines = new List<string>();
        link.Log += line => { lock (lines) lines.Add(line); };
        logged = lines;
        return link;
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void UntilLink(Func<bool> condition, LaniakeaFrame frame, LaniakeaLink link) => Until(() =>
    {
        link.Poll();
        return condition();
    }, frame);

    private static void Until(Func<bool> condition, LaniakeaFrame frame)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (true)
        {
            Frame(frame);
            if (condition()) return;
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(10);
        }
    }
}
