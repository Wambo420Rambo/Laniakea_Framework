namespace Laniakea;

/// <summary>
/// One page of the menu, for your own navigation (<see cref="MenuShell.Pages"/>).
/// The same page is always the same object, so compare with <c>==</c>.
/// </summary>
public sealed class MenuPage
{
    internal MenuPage(Model.Page page) => Source = page;

    internal Model.Page Source { get; }

    /// <summary>The page's name, as in <c>[Page("Name")]</c> or <see cref="PageList.Add"/>.</summary>
    public string Name => Source.Name;

    /// <summary>The heading the page belongs under, or null.</summary>
    public string? Group => Source.Group;

    /// <summary>The page's icon.</summary>
    public Icon Icon => Source.Icon;

    /// <summary>A <see cref="CustomIcons"/> name to draw instead of <see cref="Icon"/>, or null.</summary>
    public string? IconName => Source.IconName;

    /// <summary>The page's tabs in order; empty for a page without <c>[Tab]</c>.</summary>
    public IReadOnlyList<string> Tabs => Source.Tabs;
}
