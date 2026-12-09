using System.Collections.Frozen;

namespace Laniakea.Model;

/// <summary>Human-readable key names for tooltips and key badges.</summary>
internal static class KeyNames
{
    private static readonly FrozenDictionary<Key, (string Display, string Short)> Names =
        Enum.GetValues<Key>().Distinct().ToDictionary(key => key, key => (MakeDisplay(key), MakeShort(key)))
            .ToFrozenDictionary();

    /// <summary>Full name, e.g. "Delete", "Mouse 5", "Page Up". Made once per key.</summary>
    public static string Display(Key key) => Names.TryGetValue(key, out var name) ? name.Display : MakeDisplay(key);

    /// <summary>Badge text, e.g. "DEL", "INS", "F5". Made once per key.</summary>
    public static string Short(Key key) => Names.TryGetValue(key, out var name) ? name.Short : MakeShort(key);

    private static string MakeDisplay(Key key) => key switch
    {
        Key.None => "None",
        >= Key.Mouse1 and <= Key.Mouse5 => "Mouse " + MouseNumber(key),
        >= Key.D0 and <= Key.D9 => ((int)key - (int)Key.D0).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + ((int)key - (int)Key.NumPad0),
        Key.Escape => "Esc",
        _ => SplitWords(key.ToString()),
    };

    private static string MakeShort(Key key) => key switch
    {
        Key.Delete => "DEL",
        Key.Insert => "INS",
        Key.Escape => "ESC",
        Key.PageUp => "PGUP",
        Key.PageDown => "PGDN",
        >= Key.Mouse1 and <= Key.Mouse5 => "M" + MouseNumber(key),
        _ => MakeDisplay(key).ToUpperInvariant(),
    };

    private static int MouseNumber(Key key) => key switch
    {
        Key.Mouse1 => 1,
        Key.Mouse2 => 2,
        Key.Mouse3 => 3,
        Key.Mouse4 => 4,
        _ => 5,
    };

    // "PageUp" -> "Page Up"
    private static string SplitWords(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
}
