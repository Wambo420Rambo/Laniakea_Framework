using Laniakea.Rendering;

namespace Laniakea;

/// <summary>How the menu window behaves. Every property has a sensible default.</summary>
public sealed partial class LaniakeaOptions
{
    /// <summary>The title used when the app sets none. Neutral on purpose.</summary>
    internal const string DefaultTitle = "Overlay";

    /// <summary>Name shown at the top of the sidebar and in the window title.</summary>
    public string Title { get; init; } = DefaultTitle;

    /// <summary>Shows and hides the menu. Can't be <see cref="Key.None"/>: it is the only way to bring a hidden menu back.</summary>
    public Key MenuKey { get; init; } = Key.Insert;

    /// <summary>
    /// Closes the whole app immediately, with no confirmation. <see cref="Key.None"/> (the default) = no panic key;
    /// <see cref="Key.End"/> is a good one. Can't be <see cref="Key.Delete"/> or <see cref="Key.Backspace"/>:
    /// they delete text and are too easy to hit.
    /// </summary>
    public Key PanicKey { get; init; } = Key.None;

    /// <summary>Colours, sizes and fonts. See <see cref="Themes"/>.</summary>
    public Theme Theme { get; init; } = Themes.Dark;

    /// <summary>
    /// Saves the settings to <see cref="SettingsFile"/> whenever they change,
    /// and loads them at start-up. Off (the default): every start uses the class's defaults.
    /// </summary>
    public bool AutoSave { get; init; }

    /// <summary>
    /// The settings file. A plain name is put next to the exe; when that folder
    /// isn't writable (installed under Program Files) it goes to the per-user
    /// folder instead (see <see cref="Identity"/>). Defaults to
    /// <see cref="RuntimeIdentity.SettingsFileName"/>. A rooted path is used as given.
    /// </summary>
    public string SettingsFile
    {
        get => _settingsFile ?? EffectiveIdentity.SettingsFileName;
        init => _settingsFile = value;
    }

    /// <summary>
    /// Adds Laniakea UI's Configs page under the "Settings" group: save, load and delete
    /// named configs, and share them through the clipboard. Off by default.
    /// </summary>
    public bool ConfigsPage { get; init; }

    /// <summary>
    /// Folder for saved configs. A plain name is put next to the exe, or in
    /// the per-user folder when that folder isn't writable (like <see cref="SettingsFile"/>).
    /// </summary>
    public string ConfigsFolder { get; init; } = "configs";

    /// <summary>
    /// Adds Laniakea UI's Theme page under the "Settings" group: preset, accent colour,
    /// background picture, opacity, UI scale, watermark and notifications.
    /// The choices are saved with the settings. Off by default. Show only some of
    /// its cards with <see cref="ThemePageParts"/>; <see cref="UiScale"/>,
    /// <see cref="Watermark"/> and the notification options are its start values.
    /// </summary>
    public bool ThemePage { get; init; }

    /// <summary>
    /// False (the default): a new UI scale snaps in when the slider is let go.
    /// True: the menu resizes live while the slider is dragged.
    /// </summary>
    public bool LiveScale { get; init; }

    /// <summary>
    /// True (the default): <see cref="Bind"/>s work while the menu is open.
    /// False: no bind is active while the menu is showing.
    /// </summary>
    public bool BindsWhileMenuOpen { get; init; } = true;

    /// <summary>
    /// False (the default): the overlay shows in screenshots and recordings
    /// like any window. True: Windows leaves Laniakea UI's overlay out of screen
    /// capture (OBS display capture, screenshots, screen sharing), the way
    /// password managers hide their windows. Needs Windows 10 version 2004 or
    /// later; on older Windows a notification says it couldn't be turned on.
    /// Applies to Laniakea UI's own overlay; with <see cref="LaniakeaApp{TSettings}.Attach"/>
    /// your program owns its window.
    /// </summary>
    public bool ExcludeFromCapture { get; init; }

    /// <summary>
    /// Starts with the menu closed: the overlay (OnDraw, HUD panels) runs, and
    /// the menu key or <c>menu.Visible = true</c> opens it. No Shown or Hidden
    /// event fires for the starting state.
    /// </summary>
    public bool StartHidden { get; init; }

    /// <summary>
    /// Runs every frame, menu open or not, to draw your own things on the
    /// full-screen overlay (behind the menu): a crosshair, a counter, a label.
    /// It runs on the render thread, so keep it quick. Coordinates are screen pixels.
    /// <code>OnDraw = draw => draw.Circle(draw.Screen / 2, 4, Theme.Rgb(0xFFFFFF))</code>
    /// </summary>
    public Action<DrawContext>? OnDraw { get; init; }

    /// <summary>
    /// Runs once when the app closes (Exit app, the panic key, <c>Stop</c> or an
    /// error), after the final save attempt, on Laniakea UI's render thread (with
    /// <c>Attach</c>: the thread that draws the closing frame). The process
    /// keeps running afterwards. If the menu can't start inside
    /// <see cref="LaniakeaMenu.Run"/>, it runs there, on the caller's thread.
    /// Use it to stop your own work cleanly.
    /// </summary>
    public Action? OnClose { get; init; }

    /// <summary>
    /// The version of your settings class, written to the settings file. Raise
    /// it when you change the class in a way <see cref="SavedAsAttribute"/>
    /// can't cover, and handle the old shape in <see cref="OnMigrate"/>.
    /// </summary>
    public int SettingsVersion { get; init; } = 1;

    /// <summary>
    /// Called when the settings file was written by an older
    /// <see cref="SettingsVersion"/>, before anything is read from it. Gets the
    /// whole file and the version it was written with; return it changed (or
    /// a new object). The <c>settings</c> section holds your class's values.
    /// <code>OnMigrate = (file, from) =>
    /// {
    ///     if (from &lt; 2 &amp;&amp; file["settings"] is JsonObject s &amp;&amp; s["Fov"] is { } fov)
    ///         s["Aim.Fov"] = fov.DeepClone(); // Fov moved into the Aim card
    ///     return file;
    /// }</code>
    /// </summary>
    public Func<System.Text.Json.Nodes.JsonObject, int, System.Text.Json.Nodes.JsonObject>? OnMigrate { get; init; }

    /// <summary>
    /// More themes for the Theme page's list, by name, next to Laniakea UI's presets.
    /// Build them in code (<c>Themes.Dark with { ... }</c>) or ship JSON files in
    /// <see cref="ThemesFolder"/> instead.
    /// </summary>
    public IReadOnlyDictionary<string, Theme>? ExtraThemes { get; init; }

    /// <summary>
    /// Where theme files (<c>*.json</c>) are read from, live: yours and the
    /// user's. A plain name is placed like <see cref="SettingsFile"/>: next to the
    /// exe, or in the per-user folder (theme files shipped next to the
    /// exe are copied there once). The Theme page's editor saves there. Null (the default) turns theme files,
    /// the editor and "Open themes folder" off; <c>"themes"</c> is the usual name. Can't be empty.
    /// </summary>
    public string? ThemesFolder { get; init; }

    /// <summary>How many lines <see cref="LaniakeaApp{TSettings}.Log"/> keeps in memory.</summary>
    public int LogSize { get; init; } = 500;

    /// <summary>Adds a Log page (under Settings) showing <see cref="LaniakeaApp{TSettings}.Log"/>, newest first.</summary>
    public bool LogPage { get; init; }

    /// <summary>
    /// A file every log line is appended to, or null for none. Relative paths
    /// are next to the exe, or in the per-user folder when that folder isn't writable. Can't be empty.
    /// </summary>
    public string? LogFile { get; init; }

    /// <summary>Throws if the options can't work together.</summary>
    internal void Validate()
    {
        if (Identity is null)
            throw new InvalidOperationException("LaniakeaOptions.Identity can't be null.");
        Identity.Validate();
        if (SettingsVersion < 1)
            throw new InvalidOperationException($"SettingsVersion must be 1 or more, not {SettingsVersion}.");
        if (MenuKey == Key.None)
            throw new InvalidOperationException(
                "LaniakeaOptions.MenuKey can't be None: the X button hides the menu and only the menu key brings it back.");
        if (PanicKey is Key.Delete or Key.Backspace)
            throw new InvalidOperationException(
                $"LaniakeaOptions.PanicKey can't be {PanicKey}: it deletes text and is too easy to hit by accident. End is a good choice.");
        if (MenuKey == PanicKey)
            throw new InvalidOperationException(
                $"LaniakeaOptions.MenuKey and PanicKey are both {MenuKey}. Pick two different keys.");
        ArgumentNullException.ThrowIfNull(Theme, nameof(Theme));
        ValidateTarget();
        ValidateMenu();
        if (ConfigsPage && string.IsNullOrWhiteSpace(ConfigsFolder))
            throw new InvalidOperationException("LaniakeaOptions.ConfigsFolder needs a folder name while ConfigsPage is on.");
        if (AutoSave && string.IsNullOrWhiteSpace(SettingsFile))
            throw new InvalidOperationException("LaniakeaOptions.SettingsFile needs a file name while AutoSave is on.");
        if (DataDirectory is not null && string.IsNullOrWhiteSpace(DataDirectory))
            throw new InvalidOperationException("LaniakeaOptions.DataDirectory can't be empty. Leave it null to use the default.");
        if (PictureFolder is not null && string.IsNullOrWhiteSpace(PictureFolder))
            throw new InvalidOperationException("LaniakeaOptions.PictureFolder can't be empty. Leave it null to use DataDirectory or the exe folder.");
        if (ThemesFolder is not null && string.IsNullOrWhiteSpace(ThemesFolder))
            throw new InvalidOperationException("LaniakeaOptions.ThemesFolder can't be empty. Leave it null for no theme files, or use \"themes\".");
        if (LogFile is not null && string.IsNullOrWhiteSpace(LogFile))
            throw new InvalidOperationException("LaniakeaOptions.LogFile can't be empty. Leave it null for no log file.");
    }
}
