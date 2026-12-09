using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A list of short texts for a <c>List&lt;string&gt;</c>: the row shows the
/// entries ("Alice, Bob +2"); clicking it opens a list where each entry has
/// a remove button and "+ Add" opens a box to type a new one (Enter adds).
/// <code>[TextList(Placeholder = "Player name")] public List&lt;string&gt; Friends = [];</code>
/// </summary>
public sealed class TextListAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>Grey hint in the box for a new entry.</summary>
    public string Placeholder { get; set; } = "";

    /// <summary>Most entries the list can hold.</summary>
    public int MaxItems { get; set; } = 20;

    /// <summary>Longest entry, in characters.</summary>
    public int MaxLength { get; set; } = 32;

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(List<string>));
        if (MaxItems < 1) throw new NotSupportedException("needs a MaxItems of at least 1");
        if (MaxLength < 1) throw new NotSupportedException("needs a MaxLength of at least 1");
        return new TextListControl(Placeholder, MaxItems, MaxLength);
    }
}
