using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A thin line inside a card, before this member's row. With a title it is a
/// small sub-heading instead: <c>[Separator("Advanced")]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class SeparatorAttribute(string title = "", [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : Attribute
{
    /// <summary>The text on the line, or empty for a plain line.</summary>
    public string Title { get; } = title;

    /// <summary>Source line, filled in by the compiler.</summary>
    public int Line { get; } = line;

    // Source file, filled in by the compiler: a partial class keeps each file\'s rows together.
    internal string? File { get; } = string.IsNullOrEmpty(file) ? null : file;
}
