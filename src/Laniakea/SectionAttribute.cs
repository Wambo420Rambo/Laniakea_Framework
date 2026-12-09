using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Starts a card on the current page. The member it sits on, and every member
/// after it, are rows in this card until the next <c>[Section]</c> or <c>[Page]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false)]
public sealed class SectionAttribute(string title, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : Attribute
{
    /// <summary>Card heading, shown in capitals.</summary>
    public string Title { get; } = title;

    /// <summary>Icon before the heading.</summary>
    public Icon Icon { get; set; }

    /// <summary>A <see cref="CustomIcons"/> name, drawn instead of <see cref="Icon"/> once it is added.</summary>
    public string? IconName { get; set; }

    /// <summary>0 = left column (default), 1 = right column.</summary>
    public int Column { get; set; }

    /// <summary>Shows the whole card only while a bool member is true (<c>"!Name"</c> for false).</summary>
    public string? ShowIf { get; set; }

    /// <summary>
    /// Dims and locks every row of the card while a bool member is false
    /// (<c>"!Name"</c> for the opposite). The member's own row, if it is in
    /// the card, stays usable so it can turn the card back on.
    /// </summary>
    public string? EnableIf { get; set; }

    /// <summary>
    /// The card starts folded to its heading. Any card with a heading can be
    /// folded and unfolded by clicking the heading.
    /// </summary>
    public bool Collapsed { get; set; }

    /// <summary>Source line, filled in by the compiler. Cards appear in file order.</summary>
    public int Line { get; } = line;

    // Source file, filled in by the compiler: a partial class keeps each file\'s rows together.
    internal string? File { get; } = string.IsNullOrEmpty(file) ? null : file;
}
