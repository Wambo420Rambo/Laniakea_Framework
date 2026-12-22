using MockMemory;
using Laniakea;
using Laniakea.Rendering;

// A menu wired to a pretend memory hook. The pieces, and how they talk:
//
//   Settings.cs    the menu: toggles and sliders the user changes
//   GameHook.cs    one method per feature: Esp(), Aimbot(), Immortality()...
//   MockProcess.cs pretend process memory: Attach / Read<T> / Write<T>, all in a dictionary
//   MockGame.cs    a pretend game that lives in that dictionary
//
// Two loops call the features:
//   - the overlay's OnDraw, every frame: Esp() reads positions and draws boxes;
//   - a hook thread, TickRate times a second: Tick() runs Aimbot(), Immortality() and the rest.
// The menu never calls the game itself; it only changes settings that the features read.
// Everything is simulated inside this program; nothing outside it is opened or changed.

var settings = new Settings();
GameHook? hook = null;

using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
{
    Title = "Mock Hook",
    Theme = Themes.Dark.WithAccent(Theme.Rgb(0x4FD6A4)) with { WindowWidth = 960, WindowHeight = 700, LeftColumnWidth = 360, ControlWidth = 200 },
    MenuKey = Key.Insert,
    PanicKey = Key.End,
    AutoSave = true,
    ConfigsPage = true,
    ThemePage = true,
    ThemesFolder = "themes",
    LogPage = true, // a "Log" page: the hook writes what it does there
    OnDraw = draw => { if (settings.Esp) hook?.Esp(draw); },
});

hook = new GameHook(settings, menu.Log);
using var game = new MockGame(hook.Memory);
if (settings.AttachOnStart) hook.Attach(settings.ProcessName);

// The hook thread: the features that change the game run here, not on the menu's thread.
var running = true;
var thread = new Thread(() =>
{
    // 1 ms timer resolution: otherwise Sleep(16) waits ~31 ms and a "60 /s" hook ticks ~32 times
    // a second, so the aimbot moves the crosshair (and the reach circle) in visible jumps.
    using var timer = TimerResolution.Fine();
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var next = 0.0;
    while (Volatile.Read(ref running))
    {
        hook.Tick();
        next += 1000.0 / Math.Max(1, settings.TickRate);
        var now = clock.Elapsed.TotalMilliseconds;
        if (next < now) next = now; // fell behind (a slow tick): don't rush to catch up
        else Thread.Sleep(Math.Max(1, (int)Math.Round(next - now)));
    }
}) { IsBackground = true, Name = "Hook" };
thread.Start();

// Log feature switches, whatever flipped them (a click, a hotkey, a config).
menu.Changed += change =>
{
    if (settings.LogChanges && change.NewValue is bool on)
        menu.Log.Info($"{change.Name} {(on ? "on" : "off")} -> GameHook.{change.Name}() {(on ? "runs" : "stops")}");
};

// A code page that shows the fake memory: what a feature would see, live.
menu.Pages.Add("Memory", ui =>
{
    ui.Card("Last mock calls", card =>
    {
        foreach (var line in hook.Memory.Recent) card.Text(line, TextStyle.Caption);
    });
    ui.Card("Fake memory (first 24 addresses)", card =>
    {
        foreach (var (address, value) in hook.Memory.Dump().Take(24))
            card.Text($"0x{address:X4}   {value}", TextStyle.Caption, address < Layout.Players ? card.Theme.Accent : null);
    });
}, Icon.Layers, "Setup");

menu.Run();
Volatile.Write(ref running, false);
