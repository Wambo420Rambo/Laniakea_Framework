using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Starts a new page in the sidebar. The member it sits on, and every member
/// after it, belong to this page until the next <c>[Page]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false)]
public sealed class PageAttribute(string name, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : Attribute
{
    /// <summary>Text in the sidebar and the page title.</summary>
    public string Name { get; } = name;

    /// <summary>Sidebar heading this page is listed under, e.g. "Combat".</summary>
    public string? Group { get; set; }

    /// <summary>Icon next to the page name in the sidebar.</summary>
    public Icon Icon { get; set; }

    /// <summary>A <see cref="CustomIcons"/> name, drawn instead of <see cref="Icon"/> once it is added.</summary>
    public string? IconName { get; set; }

    /// <summary>Source line, filled in by the compiler. Pages appear in file order.</summary>
    public int Line { get; } = line;

    // Source file, filled in by the compiler: a partial class keeps each file\'s rows together.
    internal string? File { get; } = string.IsNullOrEmpty(file) ? null : file;
}
