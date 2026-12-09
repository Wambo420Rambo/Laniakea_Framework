using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Starts a tab on the current page: the cards after it, up to the next
/// <c>[Tab]</c> or <c>[Page]</c>, show only while that tab is picked. The tabs
/// sit in the top bar, beside the page title.
/// <code>
/// [Page("Aimbot")]
/// [Tab("Rifle")]  [Section("Targeting")] ...
/// [Tab("Pistol")] [Section("Targeting")] ...
/// </code>
/// Put it on the same member as the first <c>[Section]</c> of the tab.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class TabAttribute(string name, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : Attribute
{
    /// <summary>The tab's name.</summary>
    public string Name { get; } = name;

    /// <summary>Source line, filled in by the compiler.</summary>
    public int Line { get; } = line;

    // Source file, filled in by the compiler: a partial class keeps each file\'s rows together.
    internal string? File { get; } = string.IsNullOrEmpty(file) ? null : file;
}
