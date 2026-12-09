namespace Laniakea;

// Which characters the menu can draw, and with which font files.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// The scripts the menu's fonts can draw, on top of Western European
    /// text (Latin-1 and common punctuation), which is always there. A
    /// character outside them shows as a box. Turn on what your
    /// <see cref="Translate"/> or your own labels need:
    /// <code>Glyphs = Glyphs.LatinExtended | Glyphs.Cyrillic</code>
    /// <see cref="Glyphs.LatinExtended"/>, <see cref="Glyphs.Greek"/> and
    /// <see cref="Glyphs.Cyrillic"/> come from the menu's own font.
    /// <see cref="Glyphs.Japanese"/>, <see cref="Glyphs.Chinese"/> and
    /// <see cref="Glyphs.Korean"/> are merged in from <see cref="FontFiles.Fallback"/>,
    /// or from the font Windows ships for that language; they make the font
    /// atlas much bigger, so text drawn larger than the theme's sizes is then
    /// scaled up instead of baked twice. Default: <see cref="Glyphs.Latin"/>.
    /// </summary>
    public Glyphs Glyphs { get; init; } = Glyphs.Latin;

    /// <summary>
    /// Your own font files instead of Inter (shipped in <c>Fonts/</c> next to
    /// the exe) and Segoe UI. Null (the default): Laniakea UI's fonts.
    /// </summary>
    public FontFiles? Fonts { get; init; }
}

/// <summary>Scripts the menu's fonts can draw. See <see cref="LaniakeaOptions.Glyphs"/>.</summary>
[Flags]
public enum Glyphs
{
    /// <summary>Western European text: Latin-1, punctuation, arrows. Always included.</summary>
    Latin = 0,

    /// <summary>Central and Eastern European, Turkish, Baltic and Vietnamese letters (ą ł ő č ş ă ơ ...).</summary>
    LatinExtended = 1,

    /// <summary>Greek.</summary>
    Greek = 2,

    /// <summary>Cyrillic: Russian, Ukrainian, Bulgarian, Serbian ...</summary>
    Cyrillic = 4,

    /// <summary>Japanese: kana and the common kanji. Merged in from a second font.</summary>
    Japanese = 8,

    /// <summary>Simplified Chinese, the common characters. Merged in from a second font.</summary>
    Chinese = 16,

    /// <summary>Korean Hangul. Merged in from a second font.</summary>
    Korean = 32,
}

/// <summary>
/// Font files for <see cref="LaniakeaOptions.Fonts"/>. A relative path is
/// next to the exe. A file that is missing is reported once as a
/// notification, and Laniakea UI's own font is used instead.
/// <code>Fonts = new FontFiles { Regular = "Fonts/MyFont-Regular.ttf", SemiBold = "Fonts/MyFont-Bold.ttf" }</code>
/// </summary>
public sealed class FontFiles
{
    /// <summary>Body text. Null: Laniakea UI's font.</summary>
    public string? Regular { get; init; }

    /// <summary>Captions and small labels. Null: <see cref="Regular"/> when that is set, else Laniakea UI's font.</summary>
    public string? Medium { get; init; }

    /// <summary>Titles. Null: <see cref="Medium"/>, then <see cref="Regular"/>, else Laniakea UI's font.</summary>
    public string? SemiBold { get; init; }

    /// <summary>
    /// A font merged in for the Japanese, Chinese and Korean characters of
    /// <see cref="LaniakeaOptions.Glyphs"/> (for example a Noto Sans CJK file you ship).
    /// Null: the font Windows ships for that language (Yu Gothic or Meiryo,
    /// Microsoft YaHei, Malgun Gothic). With only this set, the main font stays Laniakea UI's:
    /// <code>Fonts = new FontFiles { Fallback = "Fonts/NotoSansCJK-Regular.ttc" }</code>
    /// </summary>
    public string? Fallback { get; init; }
}
