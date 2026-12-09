namespace Laniakea.Model;

/// <summary>Collects pages, tabs and sections while the members are walked in file order.</summary>
internal sealed class MenuBuilder
{
    private const string DefaultPageName = "Settings";

    private readonly List<Page> _pages = [];
    private PageAttribute? _page;
    private string? _tab;
    private readonly HashSet<string> _tabs = [];
    private List<Section> _sections = [];
    private SectionAttribute? _section;
    private Condition? _sectionShowIf;
    private Condition? _sectionEnableIf;
    private List<Row> _rows = [];

    // Rows to move under another row's options cog once every row exists: (row, its list, parent name, where).
    private readonly List<(Row Row, List<Row> Owner, string Parent, string Where)> _options = [];

    public void StartPage(PageAttribute page, string where)
    {
        EndPage();
        if (string.IsNullOrWhiteSpace(page.Name))
            throw new InvalidOperationException($"{where}: the page needs a name.");
        if (_pages.Any(existing => existing.Name.Equals(page.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"{where}: there is already a page called \"{page.Name}\".");
        _page = page;
    }

    public void StartTab(TabAttribute tab, string where)
    {
        EndSection();
        if (string.IsNullOrWhiteSpace(tab.Name))
            throw new InvalidOperationException($"{where}: the tab needs a name.");
        if (!_tabs.Add(tab.Name))
            throw new InvalidOperationException($"{where}: this page already has a tab called \"{tab.Name}\".");
        _tab = tab.Name;
    }

    public void StartSection(SectionAttribute section, Condition? showIf, Condition? enableIf, string where)
    {
        EndSection();
        if (section.Column is not (0 or 1))
            throw new InvalidOperationException(
                $"{where}: Column must be 0 (left) or 1 (right), not {section.Column}.");
        _section = section;
        _sectionShowIf = showIf;
        _sectionEnableIf = enableIf;
    }

    /// <summary>Adds a row to the current card, or, with <paramref name="optionsOf"/>, under that row's options cog.</summary>
    public void AddRow(Row row, string? optionsOf, string where)
    {
        if (row.Control.Hidden)
        {
            Hidden.Add(row);
            return;
        }

        _rows.Add(row);
        if (!string.IsNullOrWhiteSpace(optionsOf))
            _options.Add((row, _rows, optionsOf.Trim(), where));
    }

    /// <summary>Saved rows that are never shown (<c>[Saved]</c>).</summary>
    public List<Row> Hidden { get; } = [];

    /// <summary>Closes the current card: rows after a nested settings card go in a new one.</summary>
    public void EndCard() => EndSection();

    public IReadOnlyList<Page> Finish()
    {
        EndPage();
        if (_pages.Count == 0)
            _pages.Add(new Page(DefaultPageName, null, Icon.Sliders, []));
        MoveOptions();
        return _pages;
    }

    private void MoveOptions()
    {
        var rows = _pages.SelectMany(p => p.Sections).SelectMany(s => s.Rows).ToList();
        foreach (var (row, owner, parentName, where) in _options)
        {
            var parent = rows.FirstOrDefault(r => r.Member?.Name == parentName && !ReferenceEquals(r, row));
            if (parent is null)
                throw new InvalidOperationException($"{where}: OptionsOf = \"{parentName}\", but there is no row for a member called {parentName}.");
            if (_options.Any(o => ReferenceEquals(o.Row, parent)))
                throw new InvalidOperationException($"{where}: OptionsOf = \"{parentName}\", but {parentName} is itself an option. Options can't be nested.");
            if (row.Options.Count > 0 || _options.Any(o => o.Parent == row.Member?.Name))
                throw new InvalidOperationException($"{where}: a row with options can't itself be an option.");
            owner.Remove(row);
            row.Parent = parent;
            parent.Options.Add(row);
        }
    }

    private void EndSection()
    {
        if (_sectionEnableIf is { } enableIf)
            foreach (var row in _rows.Where(row => row.Member?.Name != enableIf.Member?.Name))
                row.CardEnableIf = enableIf;

        // Rows before the first [Section] of a page get an untitled card.
        if (_section is not null || _rows.Count > 0)
            _sections.Add(new Section(_section?.Title ?? "", _section?.Icon ?? Icon.None, _section?.Column ?? 0, _rows)
            {
                Tab = _tab,
                ShowIf = _sectionShowIf,
                Collapsed = _section?.Collapsed ?? false,
                IconName = _section?.IconName,
            });

        _section = null;
        _sectionShowIf = null;
        _sectionEnableIf = null;
        _rows = [];
    }

    private void EndPage()
    {
        EndSection();

        // Content before the first [Page] (or a class with no [Page]) goes on a "Settings" page.
        if (_page is not null || _sections.Count > 0)
        {
            _pages.Add(_page is null
                ? new Page(DefaultPageName, null, Icon.Sliders, _sections)
                : new Page(_page.Name, _page.Group, _page.Icon, _sections) { IconName = _page.IconName });
        }

        _page = null;
        _tab = null;
        _tabs.Clear();
        _sections = [];
    }
}
