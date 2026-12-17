
namespace Laniakea.Model;

/// <summary>
/// The menu's structure, read once from the settings class.
/// <para>Threads: pages are added and removed on the render thread only, but
/// <see cref="Pages"/>, <see cref="Groups"/>, <see cref="AllRows"/> and
/// <see cref="RowsOf"/> are read from any thread (<c>menu.Set</c>, <c>Watch</c>,
/// <c>ShowPage</c>, <c>Pages.Names</c>). So the page list is never changed in
/// place: every add or remove publishes a new array (copy-on-write), and a
/// reader always walks one complete list. Rows themselves never change after
/// the build (code pages have none), so the member-name index is built once.</para>
/// </summary>
internal sealed class MenuModel
{
    private volatile Page[] _pages;
    private volatile IReadOnlyList<PageGroup> _groups = [];
    private int _ownPagesAt; // code pages go before Laniakea UI's own pages (Configs, Theme)
    private readonly Dictionary<string, Row[]> _byMember;

    public IReadOnlyList<Page> Pages => _pages;
    public IReadOnlyList<PageGroup> Groups => _groups;

    /// <summary>Goes up by one whenever a page is added or removed at runtime; search rebuilds on it.</summary>
    public int Version { get; private set; }

    /// <summary>The first <c>[Profile]</c> row, shown in the sidebar, or null if there is none.</summary>
    public SearchResult? Profile { get; }

    private readonly IReadOnlyList<Row> _hidden;

    private MenuModel(IReadOnlyList<Page> pages, IReadOnlyList<Row> hidden, int ownPagesAt = -1)
    {
        _pages = [.. pages];
        _hidden = hidden;
        _ownPagesAt = ownPagesAt < 0 ? _pages.Length : ownPagesAt;
        Regroup();
        EnsureUniqueIds(AllRows);
        _byMember = AllRows
            .Where(row => row.Member is { IsMethod: false })
            .GroupBy(row => row.Member!.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        Profile = pages
            .SelectMany(page => page.Sections.SelectMany(section => section.Rows
                .Where(row => row.Control is ProfileControl)
                .Select(row => new SearchResult(page, section, row))))
            .FirstOrDefault();
    }

    // Independently annotated hidden members can share a path and still have
    // different saved keys and typed selectors. Keep their ImGui state separate.
    private static void EnsureUniqueIds(IReadOnlyList<Row> rows)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (used.Add(row.Id)) continue;
            var id = row.Id;
            var index = 2;
            string distinct;
            do { distinct = id + "~" + index++; } while (!used.Add(distinct));
            row.DisambiguateId(distinct);
        }
    }

    // Groups appear in the order their first page appears.
    private void Regroup() => _groups = _pages
        .GroupBy(page => page.Group)
        .Select(group => new PageGroup(group.Key, group.ToList()))
        .ToList();

    /// <summary>Adds a code page at <paramref name="index"/>, at most after the developer's last page (on the render thread, or before the menu starts).</summary>
    public void AddPage(Page page, int index = int.MaxValue)
    {
        var pages = _pages;
        if (pages.Any(existing => existing.Name.Equals(page.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"There is already a page called \"{page.Name}\".", nameof(page));
        var at = Math.Min(index, _ownPagesAt);
        _pages = [.. pages[..at], page, .. pages[at..]];
        _ownPagesAt++;
        Version++;
        Regroup();
    }

    /// <summary>Removes a code page. False if there is none by that name (pages from attributes can't be removed).</summary>
    public bool RemovePage(string name)
    {
        var pages = _pages;
        var index = Array.FindIndex(pages, page => page.Custom is not null && page.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;
        _pages = [.. pages[..index], .. pages[(index + 1)..]];
        pages[index].ReleaseCustom();
        if (index < _ownPagesAt) _ownPagesAt--;
        Version++;
        Regroup();
        return true;
    }

    /// <summary>Every row on every page, options under cogs included.</summary>
    public IReadOnlyList<Row> AllRows
    {
        get
        {
            // Made once per page list (pages change rarely, rows never): no LINQ walk per call.
            var pages = _pages;
            if (_allRows is { } cached && ReferenceEquals(cached.Pages, pages)) return cached.Rows;
            var rows = pages.SelectMany(page => page.Sections).SelectMany(section => section.AllRows).Concat(_hidden).ToArray();
            _allRows = new RowList(pages, rows);
            return rows;
        }
    }

    private sealed record RowList(Page[] Pages, Row[] Rows);

    private volatile RowList? _allRows;

    /// <summary>
    /// The rows bound to the member <paramref name="name"/> ("Fov", "Aim.Fov"),
    /// methods left out, in menu order; empty when there is none. Safe from any
    /// thread and cheap: the index is built once.
    /// </summary>
    public IReadOnlyList<Row> RowsOf(string name) => _byMember.TryGetValue(name, out var rows) ? rows : [];

    /// <summary>
    /// Walks the members of <paramref name="settings"/> in file order.
    /// <c>[Page]</c> starts a page, <c>[Tab]</c> a tab, <c>[Section]</c> a card,
    /// a control attribute adds a row bound to that member. Mistakes in the
    /// settings class throw an <see cref="InvalidOperationException"/> that
    /// names the member. <paramref name="store"/> is the settings file section
    /// the rows are saved in.
    /// </summary>
    public static MenuModel Build(object settings, string store = Rows.UserStore, HashSet<Type>? listPath = null)
    {
        var builder = new MenuBuilder();
        Walk(builder, settings, store, null, "", 0, listPath);
        return new MenuModel(builder.Finish(), builder.Hidden);
    }

    // One settings object's members; a [Section] or [Page] on a member whose
    // type is a class becomes a card or page with that object's own members.
    private static void Walk(MenuBuilder builder, object settings, string store, MemberBinding? owner, string prefix, int depth,
        HashSet<Type>? listPath)
    {
        foreach (var member in MemberOrder.InFileOrder(settings.GetType()))
        {
            if (member.Attribute<PageAttribute>() is { } page)
                builder.StartPage(page, Rows.Where(member, "Page"));
            if (member.Attribute<TabAttribute>() is { } tab)
                builder.StartTab(tab, Rows.Where(member, "Tab"));
            if (member.Attribute<SectionAttribute>() is { } section)
                builder.StartSection(section, Rows.Condition(settings, member, section.ShowIf, "Section", "ShowIf", owner),
                    Rows.Condition(settings, member, section.EnableIf, "Section", "EnableIf", owner), Rows.Where(member, "Section"));
            if (member.Attribute<SeparatorAttribute>() is { } separator)
                builder.AddRow(Rows.Separator(member, separator, store, prefix), null, "");
            if (member.Attribute<ControlAttribute>() is { } control)
                builder.AddRow(Rows.Create(settings, member, control, store, owner, prefix, listPath),
                    string.IsNullOrWhiteSpace(control.OptionsOf) ? null : prefix + control.OptionsOf.Trim(), Rows.Where(member, control));
            else if (Nested.Holds(member))
            {
                var (inner, binding) = Nested.Open(settings, member, owner, prefix, depth);
                Walk(builder, inner, store, binding, binding.Name + ".", depth + 1, listPath);
                builder.EndCard();
            }
        }
    }

    /// <summary>The same menu with only the pages <paramref name="keep"/> accepts.</summary>
    public MenuModel Only(Func<Page, bool> keep) => new(Pages.Where(keep).ToList(), _hidden);

    /// <summary>The same menu with each page replaced by <paramref name="change"/>'s result.</summary>
    public MenuModel Map(Func<Page, Page> change) => new(Pages.Select(change).ToList(), _hidden);

    /// <summary>The developer's menu followed by Laniakea UI's own pages (Configs, Theme).</summary>
    public static MenuModel Combine(MenuModel first, MenuModel second)
    {
        foreach (var page in second.Pages)
            if (first.Pages.Any(existing => existing.Name.Equals(page.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(
                    $"There is already a page called \"{page.Name}\". Laniakea UI adds its own {page.Name} page: rename yours, " +
                    "or turn Laniakea UI's off in LaniakeaOptions.");
        return new MenuModel([.. first.Pages, .. second.Pages], [.. first._hidden, .. second._hidden], first.Pages.Count);
    }
}
