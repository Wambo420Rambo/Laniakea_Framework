namespace Laniakea;

/// <summary>
/// The parts of Laniakea UI's menu frame around your pages (<see cref="LaniakeaOptions.MenuParts"/>).
/// All are on by default; leave one out to turn it off.
/// <code>MenuParts = MenuParts.All &amp; ~MenuParts.UnloadButton</code>
/// </summary>
[Flags]
public enum MenuParts
{
    /// <summary>None of them.</summary>
    None = 0,

    /// <summary>
    /// The Exit app button at the bottom of the sidebar; a second click after 300 ms, within three seconds, confirms exit.
    /// Without it, the app closes through the panic key, <c>Stop</c> or your own button.
    /// </summary>
    UnloadButton = 1,

    /// <summary>The X in the top bar, which hides the menu. The menu key always works.</summary>
    CloseButton = 2,

    /// <summary>The search field in the sidebar and Ctrl+K.</summary>
    Search = 4,

    /// <summary>Ctrl+Z undoes the last change; Ctrl+Y (or Ctrl+Shift+Z) redoes it.</summary>
    Undo = 8,

    /// <summary>A right-click on a row's label puts its value back to the default.</summary>
    ResetOnRightClick = 16,

    /// <summary>
    /// Laniakea UI's own notifications: "Fov on" when a hotkey flips a toggle, "Undid …",
    /// "… is back to its default", "Nothing to undo" and "Loaded config …".
    /// Errors always show, and your own <see cref="LaniakeaMenu.Notify"/> calls are not affected.
    /// </summary>
    Notices = 32,

    /// <summary>Every part (the default).</summary>
    All = UnloadButton | CloseButton | Search | Undo | ResetOnRightClick | Notices,
}

/// <summary>
/// The cards of Laniakea UI's Theme page (<see cref="LaniakeaOptions.ThemePageParts"/>), used
/// when <see cref="LaniakeaOptions.ThemePage"/> is on. Cards left out are not shown;
/// their values come from <see cref="LaniakeaOptions"/> instead.
/// </summary>
[Flags]
public enum ThemePageParts
{
    /// <summary>No card: the same as <see cref="LaniakeaOptions.ThemePage"/> off.</summary>
    None = 0,

    /// <summary>Preset, accent colour, opacity, reset and share.</summary>
    Colours = 1,

    /// <summary>The background picture.</summary>
    Background = 2,

    /// <summary>The UI scale.</summary>
    Size = 4,

    /// <summary>Watermark and notifications.</summary>
    Overlay = 8,

    /// <summary>Every card (the default).</summary>
    All = Colours | Background | Size | Overlay,
}
