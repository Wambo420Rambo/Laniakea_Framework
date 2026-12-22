using System;
using System.Collections.Generic;

namespace Laniakea.Bridge;

/// <summary>
/// Spots a likely typo in a setting, value or button name: the closest known
/// name, for messages like "did you mean "Immortality"?". Shared by both sides.
/// </summary>
internal static class Names
{
    /// <summary>" Did you mean "X"?" for the closest of <paramref name="known"/>, or "" when none is close.</summary>
    public static string Hint(string name, IEnumerable<string> known)
    {
        var best = Closest(name, known);
        return best is null ? "" : $" Did you mean \"{best}\"?";
    }

    /// <summary>The known name that differs only in case, or by at most a quarter of its letters (at least 2); else null.</summary>
    public static string? Closest(string name, IEnumerable<string> known)
    {
        if (!LineFramer.ValidName(name)) return null;
        var normalized = name.ToUpperInvariant();
        string? best = null;
        var bestDistance = int.MaxValue;
        foreach (var candidate in known)
        {
            if (string.Equals(candidate, name, StringComparison.Ordinal)) continue;
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) return candidate;
            if (!LineFramer.ValidName(candidate)) continue;
            var distance = Distance(normalized, candidate.ToUpperInvariant());
            if (distance < bestDistance) (best, bestDistance) = (candidate, distance);
        }

        return bestDistance <= Math.Max(2, name.Length / 4) ? best : null;
    }

    // Levenshtein distance, two rows.
    private static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
