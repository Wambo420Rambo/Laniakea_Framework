namespace Laniakea.Model;

/// <summary>One thing search can jump to: a page, or a setting on a page.</summary>
internal sealed record SearchResult(Page Page, Section? Section, Row? Row)
{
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
internal sealed class SearchIndex(MenuModel model)
{
    private SearchResult[] _entries = [];
    private int _version = -1;

    // Pages can be added or removed at runtime; rebuild when the model says its page list changed.
    private void Refresh()
    {
        if (_version == model.Version) return;
        _version = model.Version;
        _entries = model.Pages
            .SelectMany(page => page.Sections
                .SelectMany(section => section.AllRows
                    .Where(row => row.Member is not null && row.Label.Length > 0)
                    .Select(row => new SearchResult(page, section, row)))
                .Prepend(new SearchResult(page, null, null)))
            .ToArray();
    }

    public IReadOnlyList<SearchResult> Find(string query, int limit = 8)
    {
        query = query.Trim();
        if (query.Length == 0) return [];
        Refresh();

        return _entries
            .Where(entry => entry.Row is null || entry.Row.Visible && (entry.Section?.Visible ?? true))
            .Select(entry => (entry, score: Score(entry, query)))
            .Where(match => match.score > 0)
            .OrderByDescending(match => match.score)
            .Take(limit)
            .Select(match => match.entry)
            .ToList();
    }

    // 0 = no match. Higher is better; ties keep menu order (OrderBy is stable).
    private static int Score(SearchResult entry, string query)
    {
        var score = Match(entry.Title, query) * 2;
        if (score == 0 && entry.Section is { } section)
            score = Match(section.Title, query); // "filters" finds every row of the Filters card
        if (score == 0 && entry.Row?.Description is { } description && query.Length >= 3)
            score = Match(description, query) > 0 ? 1 : 0;
        if (score > 0 && entry.Row is null) score += 1;
        return score;
    }

    // 3: whole text starts with it, 2: a word starts with it, 1: inside a word.
    private static int Match(string text, string query)
    {
        var at = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return 0;
        if (at == 0) return 3;
        return text.Split(' ').Any(word => word.StartsWith(query, StringComparison.OrdinalIgnoreCase)) ? 2 : 1;
    }
}
