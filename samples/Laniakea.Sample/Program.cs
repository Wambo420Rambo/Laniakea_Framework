using System.Numerics;
using Laniakea;
using Laniakea.Rendering;

var settings = new Settings();

// Create builds the menu without opening it, so you can hook into it first.
// (LaniakeaMenu.Run(settings, options) is the one-line version without events.)
using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
{
    Title    = "Overlay",
    // DataDirectory = "data", // settings, configs, themes, logs and pictures in one folder
    MenuKey  = Key.Insert,   // show / hide the menu
    PanicKey = Key.End,      // closes the whole app immediately (never Delete: it deletes text)

    // Every extra is off until you turn it on:
    AutoSave     = true,     // save the settings when they change, load them at start
    ConfigsPage  = true,     // Settings > Configs: named configs and share codes
    LogPage      = true,     // Bridge status and copyable diagnostics
    LogFile      = "laniakea-menu.log",
    ThemePage    = true,     // Settings > Theme: presets, accent, background, scale
    ThemesFolder = "themes", // theme files (ember.json, frost.json) and the theme editor
    FlipModelSwapChain = args.Contains("--flip"), // experimental: the flip-model swap chain
    // Glyphs = Glyphs.LatinExtended | Glyphs.Cyrillic, // more scripts for Translate or your labels

    Theme    = SampleTheme.Value, // bigger than the default, see SampleTheme.cs
    // ExcludeFromCapture = true, // leave the overlay out of OBS display capture and screenshots
    // Target = "Bloodshed.exe",  // sit on this game's window (follows it, keys only work while it's in front)
    //                            // and the menu closes with the game (CloseWhenTargetExits = false to keep it)

    // Your own drawing on the overlay, every frame: here the Recoil page's
    // crosshair, drawn in the middle of the game (the screen without a Target) with its colour and size.
    OnDraw = draw =>
    {
        if (!settings.RecoilCrosshair) return;
        var painter = draw.Painter;
        var centre = draw.Target.Center;
        var size = settings.CrosshairSize;
        var colour = settings.CrosshairColor;
        switch (settings.CrosshairStyle)
        {
            case CrosshairStyle.Dot:
                painter.CircleFill(centre, size * 0.4f, colour);
                break;
            case CrosshairStyle.Circle:
                painter.Circle(centre, size, colour, 1.5f);
                break;
            default:
                painter.Line(centre - new Vector2(size, 0), centre + new Vector2(size + 1, 0), colour, 1.5f);
                painter.Line(centre - new Vector2(0, size), centre + new Vector2(0, size + 1), colour, 1.5f);
                break;
        }
    },
});

// Every setting that changes, whatever changed it (the user, a hotkey, Reset, a config, the file, menu.Set).
menu.Changed += change =>
{
    if (change.Name == nameof(Settings.TriggerEnabled))
        Console.WriteLine($"Triggerbot {((bool)change.NewValue! ? "on" : "off")} ({change.Reason})");
};

// A page written in code instead of attributes: immediate widgets, like ImGui
// or React. Plain variables live as long as the app; Saved values go in the
// settings file too.
var notes = "";
var greeting = true;
var volume = menu.Saved("volume", 0.8f);
menu.Pages.Add("Playground", ui =>
{
    ui.Card("Sound", card =>
    {
        card.Slider("Volume", volume, 0f, 1f, format: "0%");
        card.Toggle("Say hello", ref greeting);
    });
    ui.TextBox("Notes", ref notes, "Anything you like");
    if (ui.Button("Play a click")) Sound.Play(SampleSounds.Click);
    ui.Same();
    if (ui.Button("Close the menu")) menu.Visible = false;
}, Icon.Bolt, "Code");

// The newer widgets (number box, table, graph, dates, tree, right-click menu, confirm): see WidgetsPage.cs.
WidgetsPage.Add(menu);

// A panel: a small window on the overlay that the user drags (by its title)
// and resizes while the menu is open. Where they leave it is saved.
var radar = menu.Panels.Add("Radar", ui =>
{
    var area = ui.Next(ui.Width); // a square as wide as the panel
    var painter = ui.Painter;
    var theme = ui.Theme;
    var centre = area.Center;
    var radius = area.W / 2f - 4f;
    var fill = theme.Surface with { W = settings.RadarOpacity / 100f };
    if (settings.RadarShape == RadarShape.Circle)
    {
        if (settings.RadarFill) painter.CircleFill(centre, radius, fill, 48);
        painter.Circle(centre, radius, theme.Line2, 1.5f);
    }
    else
    {
        var box = new Rect(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
        if (settings.RadarFill) painter.Fill(box, fill, 6f);
        painter.Border(box, theme.Line2, 6f, 1.5f);
    }
    painter.Line(centre - new Vector2(radius, 0), centre + new Vector2(radius, 0), theme.Line);
    painter.Line(centre - new Vector2(0, radius), centre + new Vector2(0, radius), theme.Line);
    foreach (var point in settings.Points)
    {
        if (!point.ShowOnRadar) continue;
        var at = area.Min + new Vector2(point.X, point.Y) / 100f * area.Size;
        painter.CircleFill(at, Mouse.Hovered(new Rect(at.X - 6, at.Y - 6, 12, 12)) ? 5f : 3.5f, theme.Accent);
    }
}, position: new Vector2(40, 260), size: new Vector2(220, 250));
radar.ShowsWhenClosed = true;   // a HUD: stays up when the menu is closed (clicks still go to the game)
radar.FrameWhenClosed = false;  // with the menu closed only the radar itself shows; the box returns with the menu
radar.Closable = true;          // an ✕ in its title while the menu is open
radar.Closed = () => menu.Set(s => s.RadarEnabled = false);
menu.Watch(s => s.RadarEnabled, on => radar.Visible = on);
radar.Visible = settings.RadarEnabled;

// A link to a game mod (samples\Laniakea.Bridge.Sample plays the game here). The mod reads
// these settings, runs its code for the buttons, and sends values and notes back.
var game = menu.OpenBridge("Sample");
game.CloseWhenGameExits = false; // a real menu would close with its game (the default)
game.GameConnected += () => LaniakeaMenu.Notify("Game connected", NoticeKind.Success);
game.GameDisconnected += () => LaniakeaMenu.Notify("Game left");

menu.Loaded += () => menu.Log.Info("Overlay started. Check the footer for Bridge connection status.");
menu.Run(); // opens the overlay and waits until Unload or the panic key
