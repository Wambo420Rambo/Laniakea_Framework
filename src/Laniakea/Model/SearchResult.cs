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
