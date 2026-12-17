namespace Laniakea.Model;

// Each occurrence has its own path even when another occurrence edits the same item.
internal sealed class SearchListPath(Row owner, Lists.ListEntry item, string title, SearchListPath? parent)
{
    internal Row Owner { get; } = owner;
    internal Row RootList { get; } = parent?.RootList ?? owner;
    internal Lists.ListEntry Item { get; } = item;
    internal string Title { get; } = title;
    internal SearchListPath? Parent { get; } = parent;
    internal int Depth { get; } = (parent?.Depth ?? 0) + 1;

    internal bool ContainsItem(object item)
    {
        for (var path = this; path is not null; path = path.Parent)
            if (ReferenceEquals(path.Item.Item, item)) return true;
        return false;
    }

    private string? _trail;
    internal string Trail => _trail ??= Parent is { } previous ? $"{previous.Trail} · {Title}" : Title;
}

/// <summary>One thing search can jump to: a page, or a setting on a page.</summary>
internal sealed class SearchResult(Page page, Section? section, Row? row, SearchListPath? path = null)
{
    public Page Page { get; } = page;
    public Section? Section { get; } = section;
    public Row? Row { get; } = row;
    internal SearchListPath? Path { get; } = path;
    public Lists.ListEntry? Item => Path?.Item;
    public Row? List => Path?.RootList;

    internal bool SameTarget(SearchResult other) =>
        ReferenceEquals(Page, other.Page) && ReferenceEquals(Row, other.Row) &&
        ReferenceEquals(Item, other.Item) && ReferenceEquals(List, other.List);

    internal bool Available
    {
        get
        {
            if (!(Row?.Searchable ?? true) || !(Section?.ShowIf?.IsMet() ?? true)) return false;
            for (var ancestor = Path; ancestor is not null; ancestor = ancestor.Parent)
                if (!ancestor.Owner.Searchable) return false;
            return true;
        }
    }

    internal void Expand()
    {
        OpenOptions(Row);
        for (var ancestor = Path; ancestor is not null; ancestor = ancestor.Parent)
        {
            ancestor.Item.Open = true;
            OpenOptions(ancestor.Owner);
        }
    }

    private static void OpenOptions(Row? row)
    {
        for (var parent = row?.Parent; parent is not null; parent = parent.Parent) parent.Expanded = true;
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
        if (Path is { } path) return $"{page} · {path.Trail}";
        if (Row is null) return context.Tr(Page.Group ?? "Page");
        return Section is { Title.Length: > 0 } section ? $"{page} · {context.Tr(section.Title)}" : page;
    }

    /// <summary>Main line: the setting's label, or the page name.</summary>
    public string Title => Row?.Label ?? Page.Name;

    /// <summary>Second line: where it is, e.g. "Aimbot · Targeting", or the page's group.</summary>
    public string Where => Path is { } path ? $"{Page.Name} · {path.Trail}" : Row is null
        ? Page.Group ?? "Page"
        : Section is { Title.Length: > 0 } section ? $"{Page.Name} · {section.Title}" : Page.Name;
}
