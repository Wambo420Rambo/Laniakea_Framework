namespace Laniakea.Input;

/// <summary>Keys a text box uses for typing and editing.</summary>
internal static class TextKeys
{
    /// <summary>
    /// True for letters, digits, punctuation, space and the editing keys
    /// (Backspace, Delete, arrows, Home, End, Enter, Tab). While a text box has
    /// the keyboard, a panic key from this list types instead of closing the app.
    /// </summary>
    public static bool Contains(Key key) => key is
        (>= Key.A and <= Key.Z) or (>= Key.D0 and <= Key.D9) or (>= Key.NumPad0 and <= Key.NumPadDivide)
        or (>= Key.Semicolon and <= Key.Backtick) or (>= Key.LeftBracket and <= Key.Quote)
        or Key.Space or Key.Backspace or Key.Delete or Key.Enter or Key.Tab
        or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End;
}
