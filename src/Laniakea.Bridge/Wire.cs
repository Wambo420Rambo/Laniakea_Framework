using System.Collections.Generic;
using System.Text;

namespace Laniakea.Bridge;

/// <summary>
/// The bridge's wire format, shared by the menu (Laniakea UI) and the game side
/// (Laniakea.Bridge). One message per line (UTF-8, "\n"); fields are separated by
/// tabs; a backslash escapes tab, newline, carriage return and itself.
/// <para>Game → menu: <c>hello 3 pid</c>, <c>pub name value</c>, <c>note kind text</c>,
/// <c>put name value</c> (protocol 3: please change a setting), <c>beat</c>.</para>
/// <para>Menu → game: <c>hello 3</c>, <c>set name value</c>, ..., <c>ready</c>,
/// <c>menu open|closed</c>, <c>press name</c>, <c>no name reason</c> (protocol 3:
/// a <c>put</c> was refused), <c>error text</c>. The game is connected on
/// <c>ready</c>, after every setting has arrived.</para>
/// <para>The menu answers <c>hello</c> in the game's protocol when it talks
/// it (<see cref="OldestProtocol"/> up to its own), so a game built against
/// protocol 2 still connects to a newer menu (it just never sends <c>put</c>).</para>
/// </summary>
internal static class Wire
{
    /// <summary>This side's protocol: raised when the format changes.</summary>
    public const int Protocol = 3;

    /// <summary>The oldest protocol either side still talks.</summary>
    public const int OldestProtocol = 2;

    /// <summary>The first protocol with <c>put</c> and <c>no</c>.</summary>
    public const int PutProtocol = 3;

    /// <summary>
    /// The protocol number in a hello, when this side talks it (from <see cref="OldestProtocol"/>
    /// to <see cref="Protocol"/>); otherwise 0. A newer side is the one that talks down.
    /// </summary>
    public static int Agreed(string field) =>
        int.TryParse(field, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var version)
        && version >= OldestProtocol && version <= Protocol ? version : 0;

    public const string Hello = "hello", Ready = "ready", Set = "set", Press = "press", Menu = "menu", Error = "error";
    public const string Publish = "pub", Note = "note", Beat = "beat", Put = "put", Refused = "no";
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
