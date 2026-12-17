using System.Runtime.CompilerServices;

namespace Laniakea.Model;

/// <summary>One sidebar entry and the cards on it, split into tabs when it has <c>[Tab]</c>s.</summary>
internal sealed record Page(string Name, string? Group, Icon Icon, IReadOnlyList<Section> Sections)
{
    /// <summary>
    /// Pages are identity objects: two pages are equal only when they are the same page.
    /// The lazy handles below must not change a page's hash while it is a dictionary key.
    /// </summary>
    public bool Equals(Page? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <summary>A custom icon's name, drawn instead of <see cref="Icon"/> when it exists.</summary>
    public string? IconName { get; init; }

    /// <summary>A code page's drawing (<c>app.Pages.Add</c>), or null for a page made from attributes.</summary>
    public Action<Ui>? Custom { get => _custom; init => _custom = value; }
    private Action<Ui>? _custom;

    // A previous search result or navigation handle may still refer to the page.
    // Once removed, it must not keep the developer's drawing code alive.
    internal void ReleaseCustom() => _custom = null;

    /// <summary>The page's tabs in order, or empty for a page without <c>[Tab]</c>.</summary>
    public IReadOnlyList<string> Tabs { get; } = Sections.Select(s => s.Tab).OfType<string>().Distinct().ToList();

    /// <summary>The name and group as drawn in the breadcrumb (upper case), and the sidebar item's id, made once.</summary>
    public string NameText { get; } = Name.ToUpperInvariant();

    public string? GroupText { get; } = Group?.ToUpperInvariant();

    public string NavId { get; } = "##page:" + Name;

    /// <summary>The page as the developer's own navigation sees it, made once.</summary>
    public MenuPage Handle => _handle ??= new MenuPage(this);

    private MenuPage? _handle;

    /// <summary>The ImGui id of each tab button, made once.</summary>
    public IReadOnlyList<string> TabIds => _tabIds ??= Tabs.Select(tab => "##tab:" + Name + ":" + tab).ToList();

    private IReadOnlyList<string>? _tabIds;

    /// <summary>The cards on <paramref name="tab"/>: all cards for a page without tabs; cards before the first tab show on every tab.</summary>
    public IEnumerable<Section> On(string? tab) =>
        Tabs.Count == 0 ? Sections : Sections.Where(s => IsOn(s, tab));

    /// <summary>Whether <paramref name="section"/> shows on <paramref name="tab"/> (no allocation, for drawing).</summary>
    public bool IsOn(Section section, string? tab) =>
        Tabs.Count == 0 || section.Tab is null || section.Tab == (tab ?? Tabs[0]);
}

/// <summary>A sidebar heading with the pages listed under it.</summary>
internal sealed record PageGroup(string? Name, IReadOnlyList<Page> Pages)
{
    /// <summary>The heading as drawn (upper case), made once.</summary>
    public string? Heading { get; } = Name?.ToUpperInvariant();
}

/// <summary>A card: heading plus rows, in column 0 or 1, on one tab of its page.</summary>
internal sealed record Section(string Title, Icon Icon, int Column, IReadOnlyList<Row> Rows)
{
    /// <summary>A custom icon's name, drawn instead of <see cref="Icon"/> when it exists.</summary>
    public string? IconName { get; init; }

    /// <summary>The <c>[Tab]</c> the card is on, or null.</summary>
    public string? Tab { get; init; }

    /// <summary>Folded to its heading (clicking the heading switches it; not saved).</summary>
    public bool Collapsed { get; set; }

    /// <summary>Hides the whole card while it is not met.</summary>
    public Condition? ShowIf { get; init; }

    /// <summary>The heading as drawn (upper case), made once.</summary>
    public string HeadingText { get; } = Title.ToUpperInvariant();

    /// <summary>The ImGui id of the heading's fold strip.</summary>
    public string FoldId { get; } = "##fold." + Guid.NewGuid().ToString("N");

    /// <summary>Every row of the card, options under cogs included.</summary>
    public IEnumerable<Row> AllRows => Rows.SelectMany(r => r.WithAllOptions());

    /// <summary>Shown when its condition is met and at least one row shows (or it has no rows).</summary>
    public bool Visible
    {
        get
        {
            if (ShowIf is { } condition && !condition.IsMet()) return false;
            if (Rows.Count == 0) return true;
            for (var i = 0; i < Rows.Count; i++)
                if (Rows[i].Visible) return true;
            return false;
        }
    }
}
