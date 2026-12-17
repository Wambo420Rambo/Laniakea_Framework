namespace Laniakea.Model;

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
    private readonly List<SearchResult> _candidates = []; // matches before availability and result limits, in model order
    private SearchResult[] _results = [];
    private int _version = -1;
    private int _language = -1;
    private string? _query;
    internal int LastScoredEntryCount { get; private set; }
    private readonly List<(Row Owner, Lists.IListItemSource Source, int Count)> _lists = [];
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
                IndexRow(page, section, row, null);
        }
    }

    private void IndexRow(Page page, Section section, Row row, SearchListPath? path)
    {
        if (row.Member is null) return;
        if (row.Label.Length > 0) _entries.Add(new SearchResult(page, section, row, path));
        if (row.Control is not Lists.IListItemSource source ||
            path is { Depth: >= ListOfAttribute.MaxEditorDepth }) return;

        var items = ReadItems(source, row);
        _lists.Add((row, source, items.Count));
        var first = _items.Count;
        // Keep this list's entries contiguous for the allocation-free steady check.
        foreach (var item in items) _items.Add((item, item.Title?.Get<string>()));
        for (var i = 0; i < items.Count; i++)
        {
            var (item, title) = _items[first + i];
            // Runtime subtypes can add links that the declared schema did not have.
            if (path?.ContainsItem(item.Item) == true) continue;
            var containing = new SearchListPath(row, item, string.IsNullOrEmpty(title) ? item.Fallback : title, path);
            foreach (var child in item.Rows) IndexRow(page, section, child, containing);
        }
    }

    private bool ItemsChanged()
    {
        var i = 0;
        foreach (var (owner, source, count) in _lists)
        {
            var items = ReadItems(source, owner);
            if (items.Count != count) return true;
            for (var j = 0; j < count; j++, i++)
                if (items[j] != _items[i].Item || items[j].Title?.Get<string>() != _items[i].Title) return true;
        }
        return false;
    }

    private static IReadOnlyList<Lists.ListEntry> ReadItems(Lists.IListItemSource source, Row owner) =>
        owner.Member?.TargetOrNull is null ? [] : source.ForSearch(owner);

    public IReadOnlyList<SearchResult> Find(string query, int limit = 8)
    {
        query = query.Trim();
        if (query.Length == 0 || limit <= 0) return [];
        Refresh();
        var app = context ?? Host.LaniakeaContext.Current;
        if (_query != query || _language != app.LanguageVersion)
        {
            foreach (var bucket in _ranked) bucket.Clear();
            // Longer prefixes can only remove matches, except when descriptions
            // become eligible at three characters. Compare complete UTF-16 prefixes.
            var narrow = _language == app.LanguageVersion && _query is { Length: >= 3 } prior &&
                query.Length > prior.Length && !char.IsHighSurrogate(prior[^1]) &&
                query.StartsWith(prior, StringComparison.OrdinalIgnoreCase);
            if (!narrow) _candidates.Clear();
            var source = narrow ? _candidates : _entries;
            LastScoredEntryCount = source.Count;
            var kept = 0;
            for (var i = 0; i < LastScoredEntryCount; i++)
            {
                var entry = source[i];
                var score = Score(entry, query, app);
                if (score == 0) continue;
                _ranked[score].Add(entry);
                if (narrow) _candidates[kept] = entry;
                else _candidates.Add(entry);
                kept++;
            }
            if (narrow) _candidates.RemoveRange(kept, LastScoredEntryCount - kept);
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
        if (score == 0)
            for (var path = entry.Path; path is not null && score < 3; path = path.Parent)
                score = Math.Max(score, Match(path.Title, query));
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
