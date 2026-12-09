using System.Text;

namespace Laniakea.Model;

/// <summary>Turns member names into labels.</summary>
internal static class Labels
{
    /// <summary>
    /// <c>VisibleOnly</c> → "Visible only", <c>AimKey</c> → "Aim key",
    /// <c>EspColor</c> → "Esp color", <c>ESPColor</c> → "ESP color",
    /// <c>_fov</c> / <c>fov</c> → "Fov".
    /// </summary>
    public static string FromName(string name)
    {
        var words = new List<string>();
        var word = new StringBuilder();

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (c == '_')
            {
                Flush();
                continue;
            }

            var previous = i > 0 ? name[i - 1] : '\0';
            var next = i + 1 < name.Length ? name[i + 1] : '\0';
            var startsWord = char.IsUpper(c) && (char.IsLower(previous) || char.IsDigit(previous)
                || (char.IsUpper(previous) && char.IsLower(next)));
            if (startsWord) Flush();
            word.Append(c);
        }

        Flush();
        if (words.Count == 0) return name;

        // First word capitalised, the rest lower case; acronyms (all caps) stay as they are.
        for (var i = 0; i < words.Count; i++)
        {
            var w = words[i];
            var acronym = w.Length > 1 && w.All(ch => !char.IsLetter(ch) || char.IsUpper(ch));
            if (acronym) continue;
            words[i] = i == 0
                ? char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()
                : w.ToLowerInvariant();
        }

        return string.Join(' ', words);

        void Flush()
        {
            if (word.Length > 0) words.Add(word.ToString());
            word.Clear();
        }
    }
}
