using System.Collections.Frozen;

namespace Laniakea.Rendering;

/// <summary>
/// Remembers the text made for the last value, so a control that draws the
/// same value every frame makes no new string. Keep one per control.
/// </summary>
public sealed class TextCache<T>(Func<T, string> make)
{
    private T? _value;
    private string? _text;
    private int _languageVersion;

    /// <summary>The text for <paramref name="value"/>: made the first time, then reused while the value stays the same.</summary>
    public string Get(T value)
    {
        var version = Host.LaniakeaContext.Current.LanguageVersion;
        if (_text is not null && _languageVersion == version && EqualityComparer<T>.Default.Equals(value, _value)) return _text;
        _languageVersion = version;
        _value = value;
        return _text = make(value);
    }
}

/// <summary>Enum value names, made once per enum type (<c>ToString</c> makes a new string every call).</summary>
internal static class EnumText<T> where T : struct, Enum
{
    private static readonly FrozenDictionary<T, string> Names =
        Enum.GetValues<T>().Distinct().ToFrozenDictionary(value => value, value => value.ToString());

    /// <summary>The value's name, made once.</summary>
    public static string Of(T value) => Names.TryGetValue(value, out var name) ? name : value.ToString();
}

/// <summary>Small numbers as strings, for ImGui ids of list items, made once.</summary>
/// <summary>Whole numbers as text without allocating for 0 to 255 (shared strings), for ids and labels drawn every frame.</summary>
internal static class NumberText
{
    private static readonly string[] Small = Enumerable.Range(0, 256).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    /// <summary>The number as invariant text.</summary>
    public static string Of(int value) => value >= 0 && value < Small.Length ? Small[value] : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
