namespace Laniakea.Model;

/// <summary>One thing search can jump to: a page, or a setting on a page.</summary>
internal sealed class SearchResult(Page page, Section? section, Row? row, Lists.ListEntry? item = null, Row? list = null)
{
    public Page Page { get; } = page;
    public Section? Section { get; } = section;
    public Row? Row { get; } = row;
    public Lists.ListEntry? Item { get; } = item;
    public Row? List { get; } = list;
    internal string? IndexedItemTitle { get; init; }

    internal bool SameTarget(SearchResult other) =>
        ReferenceEquals(Page, other.Page) && ReferenceEquals(Row, other.Row) &&
        ReferenceEquals(Item, other.Item) && ReferenceEquals(List, other.List);

    internal bool Available => (Row?.Searchable ?? true) && (List?.Searchable ?? true)
        && (Section?.ShowIf?.IsMet() ?? true);

    internal void Expand()
    {
        if (Item is not null) Item.Open = true;
        for (var parent = Row?.Parent; parent is not null; parent = parent.Parent) parent.Expanded = true;
        for (var parent = List?.Parent; parent is not null; parent = parent.Parent) parent.Expanded = true;
    }

    private string? _location;
    private int _language = -1;

    internal string Location(Host.LaniakeaContext context)
    {
        if (_language == context.LanguageVersion && _location is not null) return _location;
        _language = context.LanguageVersion;
        return _location = BuildLocation(context);
    }

    private string BuildLocation(Host.LaniakeaContext context)
    {
        var page = context.Tr(Page.Name);
        if (Item is not null) return $"{page} · {IndexedItemTitle ?? Item.Fallback}";
        if (Row is null) return context.Tr(Page.Group ?? "Page");
        return Section is { Title.Length: > 0 } section ? $"{page} · {context.Tr(section.Title)}" : page;
    }

    /// <summary>Main line: the setting's label, or the page name.</summary>
    public string Title => Row?.Label ?? Page.Name;

    /// <summary>Second line: where it is, e.g. "Aimbot · Targeting", or the page's group.</summary>
    public string Where => Row is null
        ? Page.Group ?? "Page"
        : Section is { Title.Length: > 0 } section ? $"{Page.Name} · {section.Title}" : Page.Name;
}

/// <summary>
/// Search over page names, section titles, setting labels and their
/// descriptions (options under a cog included). Matches are
/// case-insensitive; words that start with the query come before matches
/// inside a word, and pages come before settings.
/// </summary>
internal sealed class SearchIndex(MenuModel model, Host.LaniakeaContext? context = null)
{
    private readonly List<SearchResult> _entries = [];
    private readonly List<SearchResult>[] _ranked = Enumerable.Range(0, 8).Select(_ => new List<SearchResult>()).ToArray();
    private readonly List<SearchResult> _visible = [];
    private SearchResult[] _results = [];
    private int _version = -1;
    private int _language = -1;
    private string? _query;
    private readonly List<(SearchResult Owner, Lists.IListItemSource Source)> _lists = [];
    private readonly List<(Lists.ListEntry Item, string? Title)> _items = [];

    private void Refresh()
    {
        if (_version == model.Version && !ItemsChanged()) return;
        _version = model.Version;
        _entries.Clear();
        _items.Clear();
        _lists.Clear();
        _query = null;
        foreach (var page in model.Pages)
        {
            _entries.Add(new SearchResult(page, null, null));
            foreach (var section in page.Sections)
            foreach (var row in section.AllRows)
            {
                if (row.Member is null) continue;
                var entry = new SearchResult(page, section, row);
                if (row.Label.Length > 0) _entries.Add(entry);
                if (row.Control is not Lists.IListItemSource source) continue;
                _lists.Add((entry, source));
                foreach (var item in source.ForSearch(row.Member))
                {
                    var title = item.Title?.Get<string>();
                    _items.Add((item, title));
                    foreach (var child in item.Rows)
                        if (child.Member is not null && child.Label.Length > 0)
                            _entries.Add(new SearchResult(page, section, child, item, row) { IndexedItemTitle = title });
                }
            }
        }
    }

    private bool ItemsChanged()
    {
        var i = 0;
        foreach (var (owner, source) in _lists)
        {
            var items = source.ForSearch(owner.Row!.Member!);
            for (var j = 0; j < items.Count; j++, i++)
                if (i >= _items.Count || items[j] != _items[i].Item ||
                    items[j].Title?.Get<string>() != _items[i].Title) return true;
        }
        return i != _items.Count;
    }

    public IReadOnlyList<SearchResult> Find(string query, int limit = 8)
    {
        query = query.Trim();
        if (query.Length == 0 || limit <= 0) return [];
        Refresh();
        var app = context ?? Host.LaniakeaContext.Current;
        if (_query != query || _language != app.LanguageVersion)
        {
            foreach (var bucket in _ranked) bucket.Clear();
            foreach (var entry in _entries)
            {
                var score = Score(entry, query, app);
                if (score > 0) _ranked[score].Add(entry);
            }
            _query = query;
            _language = app.LanguageVersion;
        }

        // Conditions can change without a new query. Retain the previous array
        // until the actual visible results change, including their order.
        _visible.Clear();
        for (var rank = 7; rank > 0 && _visible.Count < limit; rank--)
        {
            foreach (var entry in _ranked[rank])
            {
                if (!entry.Available) continue;
                _visible.Add(entry);
                if (_visible.Count == limit) break;
            }
        }
        if (_visible.Count != _results.Length || !SameResults()) _results = _visible.ToArray();
        return _results;
    }

    private bool SameResults()
    {
        for (var i = 0; i < _results.Length; i++)
            if (!ReferenceEquals(_visible[i], _results[i])) return false;
        return true;
    }

    private static int Score(SearchResult entry, string query, Host.LaniakeaContext app)
    {
        var score = Match(app.Tr(entry.Title), query) * 2;
        if (score == 0 && entry.Item is { } item)
            score = Match(entry.IndexedItemTitle ?? item.Fallback, query);
        if (score == 0 && entry.Section is { } section)
            score = Match(app.Tr(section.Title), query);
        if (score == 0 && entry.Row?.Description is { } description && query.Length >= 3)
            score = Match(app.Tr(description), query) > 0 ? 1 : 0;
        if (score > 0 && entry.Row is null) score++;
        return score;
    }

    private static int Match(string text, string query)
    {
        var span = text.AsSpan();
        var at = span.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return 0;
        if (at == 0) return 3;
        while (at >= 0)
        {
            if (at > 0 && char.IsWhiteSpace(span[at - 1])) return 2;
            span = span[(at + 1)..];
            at = span.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        }
        return 1;
    }
}
