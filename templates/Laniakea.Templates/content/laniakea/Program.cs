using System.Numerics;
using Laniakea;
using TemplateApp;

var settings = new Settings();
using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
{
    Title = "Overlay",
    // DataDirectory = "data", // settings, configs, themes, logs and pictures in one folder
    MenuKey = Key.Insert, // show and hide the menu
    PanicKey = Key.End,   // closes the app at once

    // Every extra is off until you turn it on. Delete what you don't want:
    AutoSave = true,      // save the settings when they change, load them at start
    ConfigsPage = true,   // Settings > Configs: named configs and share codes
    ThemePage = true,     // Settings > Theme: presets, accent, background, scale
    // ThemesFolder = "themes", // theme files next to the exe and the theme editor
    // Glyphs = Glyphs.LatinExtended | Glyphs.Cyrillic, // more scripts (Polish, Russian ...) for your labels
    // Target = "YourGame.exe", // sit on the game's window and follow it
});

// A panel: drag it by its title while the menu is open; its place is saved.
var hud = menu.Panels.Add("HUD", ui =>
{
    ui.Text(settings.Enabled ? "Enabled" : "Disabled");
    ui.Slider("Strength", ref settings.Strength, 0, 100, "%");
}, new Vector2(40, 200), new Vector2(240, 110));
hud.ShowsWhenClosed = true;
menu.Watch(s => s.ShowHud, on => hud.Visible = on);
hud.Visible = settings.ShowHud;

menu.Log.Info("Started");
menu.Run(); // opens the overlay and returns when the app closes
