namespace Laniakea;

// Translating the menu's text.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// Translates the text the menu draws: the built-in Configs and Theme pages,
    /// buttons, notices, and your own labels too. Called with the English (or
    /// your) text; return the translation, or <c>null</c> to keep it. Each text
    /// is asked for once and remembered, so a lookup in a dictionary is enough.
    /// <c>menu.Translate</c> switches the language while the menu runs, without a restart.
    /// Text you draw on the game (<c>Painter.TextAt</c>), text being typed and
    /// Windows message boxes are not translated. An exception counts as <c>null</c>.
    /// <code>Translate = text =&gt; German.TryGetValue(text, out var de) ? de : null,</code>
    /// </summary>
    public Func<string, string?>? Translate { get; init; }
}
