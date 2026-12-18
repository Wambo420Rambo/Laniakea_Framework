using System.Numerics;
using Laniakea;
using TemplateApp;

var settings = new Settings();
using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
{
    Title = "TemplateApp",
    ShowInTaskbar = true,
    LogPage = true,       // Settings > Log includes shortcuts and conflicts
    // DataDirectory = "data", // settings, configs, themes, logs and pictures in one folder
    // Without a Target the shortcut keys are global. The panic key always works.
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

// Apply the saved local choice after settings load, then keep the overlay in sync.
menu.Loaded += () => menu.KeyboardNavigation = settings.KeyboardNavigation;
using var keyboardNavigationWatch = menu.Watch(s => s.KeyboardNavigation, on => menu.KeyboardNavigation = on);

#if (languageSwitch)
// Add your own labels to this starter dictionary. Missing translations fall back to English.
var german = new Dictionary<string, string>
{
    ["@culture"] = "de-DE", ["Main"] = "Start", ["General"] = "Allgemein",
    ["Language"] = "Sprache", ["Enabled"] = "Aktiviert", ["Disabled"] = "Deaktiviert",
    ["Strength"] = "Stärke", ["Colour"] = "Farbe", ["Quality"] = "Qualität",
    ["Low"] = "Niedrig", ["Medium"] = "Mittel", ["High"] = "Hoch",
    ["Show the HUD panel"] = "HUD anzeigen", ["Volume"] = "Lautstärke",
    ["Reset"] = "Zurücksetzen", ["Confirm"] = "Bestätigen", ["Jump to..."] = "Suchen...",
    ["Settings"] = "Einstellungen", ["Configs"] = "Konfigurationen", ["Theme"] = "Design",
    ["UI scale"] = "UI-Skalierung", ["Size"] = "Größe",
    ["Input"] = "Eingabe", ["Keyboard navigation"] = "Tastaturnavigation",
    ["Saved"] = "Gespeichert", ["No file yet"] = "Noch keine Datei",
    ["Exit app"] = "App beenden", ["Confirm exit"] = "Beenden?",
    ["Hide the menu; the overlay stays running"] = "Menü ausblenden; das Overlay läuft weiter",
    ["Click again to exit the app"] = "Zum Beenden erneut klicken",
    ["Exit the app"] = "App beenden",
    ["Exit the app (End)"] = "App beenden (Ende)",
    ["Resize the window. To scale the text and controls, use Settings > Theme > UI scale."] =
        "Fenstergröße ändern. Text und Elemente unter Einstellungen > Design > UI-Skalierung anpassen.",
    ["Resize the window without changing the size of its text and controls."] =
        "Fenstergröße ändern, ohne Text oder Elemente zu skalieren.",
};
void UseLanguage(int index) =>
    menu.Translate = index == 1 ? text => german.GetValueOrDefault(text) : null;
menu.Loaded += () => UseLanguage(settings.Language);
using var languageWatch = menu.Watch(s => s.Language, UseLanguage);

#endif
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
return menu.Error is null ? 0 : 1;
