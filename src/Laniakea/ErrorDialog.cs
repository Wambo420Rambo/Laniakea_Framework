namespace Laniakea;

/// <summary>When Laniakea UI shows a message box for an error that closes the menu (<see cref="LaniakeaOptions.ErrorDialog"/>).</summary>
public enum ErrorDialog
{
    /// <summary>
    /// A message box when the menu runs as its own program (<see cref="LaniakeaMenu.Run{TSettings}"/>,
    /// <see cref="LaniakeaApp{TSettings}.Start"/>), none with <see cref="LaniakeaApp{TSettings}.Attach"/>:
    /// inside a game the box would stop the game's render thread and is often hidden behind a full-screen game.
    /// </summary>
    Auto,

    /// <summary>Always a message box, also with <see cref="LaniakeaApp{TSettings}.Attach"/>.</summary>
    Always,

    /// <summary>Never a message box. Handle <see cref="LaniakeaApp{TSettings}.ErrorReported"/> to show errors yourself.</summary>
    Never,
}
