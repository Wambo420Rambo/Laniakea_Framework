using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A read-only row that shows a member's value as text, for status lines
/// your code updates: <c>[Label] public string Status => _status;</c>.
/// Works on any type (<c>ToString()</c>), including get-only properties.
/// Not saved.
/// </summary>
public sealed class LabelAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>.NET format for numbers and dates, e.g. <c>"0.0"</c> or <c>"HH:mm"</c>.</summary>
    public string? Format { get; set; }

    /// <summary>Shows the text in the accent colour.</summary>
    public bool Accent { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType) => new LabelControl(Format, Accent);
}
