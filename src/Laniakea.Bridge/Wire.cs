using System.Collections.Generic;
using System.Text;

namespace Laniakea.Bridge;

/// <summary>
/// The bridge's wire format, shared by the menu (Laniakea UI) and the game side
/// (Laniakea.Bridge). One message per line (UTF-8, "\n"); fields are separated by
/// tabs; a backslash escapes tab, newline, carriage return and itself.
/// <para>Game → menu: <c>hello max pid min</c> (the protocols the game speaks; an
/// older game sends no <c>min</c>, meaning only <c>max</c>), <c>pub name value</c>, <c>note kind text</c>,
/// <c>put name value</c> (please change a setting), <c>beat</c>.</para>
/// <para>Menu → game: <c>hello version</c> (the highest protocol both speak), <c>set name value</c>, ..., <c>ready</c>,
/// <c>menu open|closed</c>, <c>press name</c>, <c>no name reason</c> (a
/// <c>put</c> was refused), <c>error text</c>, and from protocol 4 <c>beat</c> when it has been quiet. The game is connected on
/// <c>ready</c>. Either peer can flag skipped settings with <c>partial</c>.</para>
/// <para>A game and menu whose ranges don't overlap are refused before any setting is sent.</para>
/// </summary>
internal static class Wire
{
    /// <summary>The newest protocol this side speaks: raised when the format changes.</summary>
    public const int Protocol = 4;

    /// <summary>The oldest protocol this side still speaks. Raised only when support for an old format is dropped.</summary>
    public const int MinProtocol = 3;

    public const string VersionMismatchMessage = "The game plugin and menu don't match. Install both from the same mod release.";

    public static bool TryVersion(string field, out int version) =>
        int.TryParse(field, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out version);

    /// <summary>True when this side speaks <paramref name="version"/>.</summary>
    public static bool Supports(int version) => version >= MinProtocol && version <= Protocol;

    /// <summary>
    /// The highest protocol in both this side's range and <paramref name="min"/>..<paramref name="max"/>,
    /// or -1 when they don't overlap.
    /// </summary>
    public static int Negotiate(int min, int max)
    {
        var top = max < Protocol ? max : Protocol;
        var bottom = min > MinProtocol ? min : MinProtocol;
        return min <= max && top >= bottom ? top : -1;
    }

    public const string Hello = "hello", Ready = "ready", Set = "set", Press = "press", Menu = "menu", Error = "error";
    public const string Publish = "pub", Note = "note", Beat = "beat", Put = "put", Refused = "no";
    // Advisory only. Older peers can ignore this line. Never carries values.
    public const string Partial = "partial";
    public const string Open = "open", Closed = "closed";

    /// <summary>
    /// The default pipe prefix. A neutral prefix is opt-in and must be passed to
    /// both <c>OpenBridge</c> and <c>LaniakeaLink.Connect</c>.
    /// </summary>
    public const string DefaultPipePrefix = "Laniakea.Bridge";

    /// <summary>The pipe both sides use for a bridge called <paramref name="name"/>.</summary>
    public static string PipeName(string name) => PipeName(name, DefaultPipePrefix);

    /// <summary>The pipe name with <paramref name="prefix"/> (the default when it is null or empty).</summary>
    public static string PipeName(string name, string? prefix) =>
        (string.IsNullOrWhiteSpace(prefix) ? DefaultPipePrefix : prefix!.Trim()) + "." + name.Trim();

    /// <summary>One line, without its "\n": the fields joined by tabs, each escaped.</summary>
    public static string Line(params string[] fields)
    {
        if (!NeedsEscape(fields)) return string.Join("\t", fields);
        var text = new StringBuilder();
        for (var i = 0; i < fields.Length; i++)
        {
            if (i > 0) text.Append('\t');
            foreach (var c in fields[i] ?? "")
            {
                switch (c)
                {
                    case '\\': text.Append("\\\\"); break;
                    case '\t': text.Append("\\t"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    default: text.Append(c); break;
                }
            }
        }

        return text.ToString();
    }

    // Reject oversized fields before allocating the escaped line. Small values
    // need no extra scan: even three UTF-8 bytes per UTF-16 code unit fit.
    internal static bool TryBoundedLine(string command, string name, string? value, out string line, out int oversizedBytes)
    {
        var units = 3L + command.Length + name.Length + (value?.Length ?? 0); // tabs and newline
        var bytes = units > LineFramer.MaxLineBytes ? units : units > LineFramer.MaxLineBytes / 4
            ? 3L + EscapedBytes(command) + EscapedBytes(name) + EscapedBytes(value) : 0L;
        if (bytes > LineFramer.MaxLineBytes)
        {
            line = "";
            oversizedBytes = (int)System.Math.Min(bytes, int.MaxValue);
            return false;
        }
        line = Line(command, name, value!);
        oversizedBytes = 0;
        return true;
    }

    private static long EscapedBytes(string? field)
    {
        if (field is null) return 0;
        long bytes = Encoding.UTF8.GetByteCount(field);
        foreach (var c in field)
            if (c is '\\' or '\t' or '\n' or '\r') bytes++;
        return bytes;
    }

    // Most fields (names, numbers) have nothing to escape: they are joined without a builder.
    private static bool NeedsEscape(string[] fields)
    {
        foreach (var field in fields)
        {
            if (field is null) return true;
            foreach (var c in field)
                if (c is '\\' or '\t' or '\n' or '\r') return true;
        }

        return false;
    }

    /// <summary>The fields of a line from <see cref="Line"/>.</summary>
    public static List<string> Split(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\t')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\\' && i + 1 < line.Length)
            {
                var next = line[++i];
                field.Append(next switch { 't' => '\t', 'n' => '\n', 'r' => '\r', _ => next });
            }
            else
            {
                field.Append(c);
            }
        }

        fields.Add(field.ToString());
        return fields;
    }

    /// <summary>Field <paramref name="index"/>, or "" when the line is shorter.</summary>
    public static string At(this List<string> fields, int index) => index < fields.Count ? fields[index] : "";
}
