using System.Numerics;
using System.Reflection;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The target window inside a running menu: events, draw.Target, keys and focus.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class TargetRuntimeTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Toggle(Hotkey = Key.F1)] public bool HotkeyValue;
        [Keybind] public Bind Aim = new(Key.Mouse5, BindMode.Hold);
        [Keybind] public Bind Esp = new(Key.F2, BindMode.Toggle);
        [Keybind] public Bind Always = new(Key.F3, BindMode.Always);
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-target-{Guid.NewGuid():N}");
    private readonly FakeWindows _windows = new();
    private readonly HashSet<Key> _down = [];
    private Rect _drawTarget;

    public TargetRuntimeTests()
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

    private LaniakeaApp<Sample> App(string? target = "Bloodshed.exe", bool closeWithGame = true) => LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
    {
        CloseWhenTargetExits = closeWithGame,
        Title = "target-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        Target = target,
        WindowSource = _windows,
        TargetPollMilliseconds = 0,
        OnDraw = draw => _drawTarget = draw.Target,
    });

    private (LaniakeaApp<Sample> App, LaniakeaFrame Frame) Running(string? target)
    {
        var app = App(target);
        app.Setup.Context.IsKeyDown = _down.Contains; // a fake keyboard
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        return (app, frame);
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static MenuRuntime Runtime(LaniakeaApp<Sample> app) => app.Runtime!;

    private static bool KeysLive(MenuRuntime runtime) => runtime.KeysLive;

    [Fact]
    public void An_open_picker_freezes_regular_keys_and_does_not_replay_held_shortcuts()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new()
        {
            AutoSave = false, ConfigsFolder = _folder, ConfigsPage = true,
            BindsWhileMenuOpen = true, SingleInstance = false,
        });
        var context = app.Setup.Context;
        context.IsKeyDown = _down.Contains;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var configs = app.Setup.Pages!.Configs!;
        app.Settings.On = true;
        Assert.Null(configs.Store.Save("saved"));
        app.Settings.On = false;
        configs.Hotkeys["saved"] = Key.F5;
        var open = Runtime(app).MenuVisible;
        Action? finishPicker = null;
        PictureDialog.Open(context.Dialog, "test picker", run => finishPicker = run, () => null);

        _down.UnionWith([Key.Insert, Key.F1, Key.F2, Key.Mouse5]);
        Frame(frame);
        Assert.False(context.KeysAllowed);
        Assert.False(app.Settings.Aim.IsActive);
        Assert.False(app.Settings.Esp.IsActive);
        Assert.False(app.Settings.HotkeyValue);
        Assert.False(app.Settings.On);
        Assert.Equal(open, Runtime(app).MenuVisible);

        _down.Add(Key.F5); // pressed after the last open-picker frame
        Assert.IsType<Action>(finishPicker)();
        Frame(frame);
        Frame(frame);
        Assert.True(context.KeysAllowed);
        Assert.False(app.Settings.Esp.IsActive);
        Assert.False(app.Settings.HotkeyValue);
        Assert.False(app.Settings.On);
        Assert.Equal(open, Runtime(app).MenuVisible);

        _down.Clear();
        Frame(frame);
        _down.Add(Key.F1);
        _down.Add(Key.F2);
        _down.Add(Key.Mouse5);
        Frame(frame);
        Assert.True(app.Settings.HotkeyValue);
        Assert.True(app.Settings.Esp.IsActive);
        Assert.True(app.Settings.Aim.IsActive);

        _down.Clear();
        Frame(frame);
        _down.Add(Key.F5);
        _down.Add(Key.Insert);
        Frame(frame);
        Assert.True(app.Settings.On);
        Assert.NotEqual(open, Runtime(app).MenuVisible);
    }

    [Fact]
    public void Panic_remains_intentionally_global_during_a_picker()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new() { AutoSave = false, PanicKey = Key.F12, SingleInstance = false });
        var context = app.Setup.Context;
        context.IsKeyDown = _down.Contains;
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        Frame(frame);
        PictureDialog.Open(context.Dialog, "test picker", _ => { }, () => null);

        _down.Add(Key.F12);
        Frame(frame);
        Assert.Equal(1, backend.Closes);
    }

    [Fact]
    public void Found_and_lost_reach_the_app()
    {
        var app = App();
        int found = 0, lost = 0;
        app.TargetFound += () => found++;
        app.TargetLost += () => lost++;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Equal((1, 0), (found, lost));

        _windows.Running = null;
        Frame(frame);
        Assert.Equal((1, 1), (found, lost));
        app.Dispose();
    }

    [Fact]
    public void The_menu_closes_when_the_game_does()
    {
        var app = App();
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Equal(0, backend.Closes);

        _windows.Running = null;
        Frame(frame);
        Assert.Equal(1, backend.Closes);
        app.Dispose();
    }

    [Fact]
    public void The_menu_can_wait_for_the_game_to_come_back()
    {
        var app = App(closeWithGame: false);
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        Frame(frame);
        _windows.Running = null;
        Frame(frame);
        _windows.Running = "Bloodshed";
        Frame(frame);
        Assert.Equal(0, backend.Closes);
        Assert.True(Runtime(app).Target!.Showing);
        app.Dispose();
    }

    [Fact]
    public void Draw_target_is_the_games_picture_or_the_whole_screen()
    {
        var app = App();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Equal(new Rect(100, 50, 1280, 720), _drawTarget);

        Runtime(app).Origin = new Vector2(100, 50); // Laniakea UI's overlay sits on the game
        Frame(frame);
        Assert.Equal(new Rect(0, 0, 1280, 720), _drawTarget);

        _windows.Minimized = true;
        Frame(frame);
        Assert.Equal(new Rect(0, 0, 1920, 1080), _drawTarget);
        app.Dispose();
    }

    [Fact]
    public void Without_a_target_draw_target_is_the_screen_and_keys_always_count()
    {
        var app = App(target: null);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.Null(Runtime(app).Target);
        Assert.Equal(new Rect(0, 0, 1920, 1080), _drawTarget);
        Assert.True(KeysLive(Runtime(app)));
        app.Dispose();
    }

    [Fact]
    public void Keys_pause_while_another_program_is_in_front()
    {
        var app = App();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        _windows.Front = _windows.Game;
        Frame(frame);
        Assert.True(KeysLive(Runtime(app)));

        Assert.True(app.Setup.Context.KeysAllowed);

        _windows.Front = new IntPtr(500);
        Frame(frame);
        Assert.False(KeysLive(Runtime(app)));
        Assert.False(app.Setup.Context.KeysAllowed); // Hold binds read this: no Hold while another program is in front
        app.Dispose();
    }

    [Fact]
    public void Closing_the_menu_gives_the_game_its_keyboard_back()
    {
        var app = App();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        _windows.Front = _windows.Own; // the user was typing in the menu
        Frame(frame);
        Assert.True(app.Visible);

        app.Visible = false;
        Frame(frame);
        Frame(frame);
        Assert.Equal([_windows.Game], _windows.Activated);
        app.Dispose();
    }

    [Fact]
    public void A_held_key_works_with_the_game_in_front_and_not_with_another_program()
    {
        var (app, frame) = Running("Bloodshed.exe");
        _windows.Front = _windows.Game;
        _down.Add(Key.Mouse5);
        Frame(frame);
        Assert.True(app.Settings.Aim.IsActive);

        _windows.Front = new IntPtr(500); // the user switched to a browser, key still held
        Frame(frame);
        Assert.False(app.Settings.Aim.IsActive);

        _windows.Front = _windows.Own; // the menu itself counts as in front
        Frame(frame);
        Assert.True(app.Settings.Aim.IsActive);
        app.Dispose();
    }

    [Fact]
    public void Without_a_target_a_held_key_always_counts()
    {
        var (app, frame) = Running(null);
        _windows.Front = new IntPtr(500);
        _down.Add(Key.Mouse5);
        Frame(frame);
        Assert.True(app.Settings.Aim.IsActive);
        _down.Clear();
        Assert.False(app.Settings.Aim.IsActive);
        app.Dispose();
    }

    [Fact]
    public void A_toggle_that_is_on_stays_on_in_the_background_but_ignores_presses_there()
    {
        var (app, frame) = Running("Bloodshed.exe");
        _windows.Front = _windows.Game;
        _down.Add(Key.F2);
        Frame(frame);
        _down.Clear();
        Frame(frame);
        Assert.True(app.Settings.Esp.IsActive);

        _windows.Front = new IntPtr(500);
        Frame(frame);
        Assert.True(app.Settings.Esp.IsActive); // still on
        _down.Add(Key.F2);                     // a press in the other program
        Frame(frame);
        _down.Clear();
        Frame(frame);
        Assert.True(app.Settings.Esp.IsActive); // ignored
        Assert.True(app.Settings.Always.IsActive);
        app.Dispose();
    }
}
