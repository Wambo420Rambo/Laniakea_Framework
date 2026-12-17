using Laniakea.Model;

namespace Laniakea.Lists;

/// <summary>One item of a <see cref="ListOfAttribute"/> list: its rows and the ids they draw with, made once.</summary>
internal sealed class ListEntry
{
    public ListEntry(object item, Row? owner, string fallbackId, int serial, string? titleFrom)
    {
        Item = item;
        Rows = [.. MenuModel.Build(item).AllRows.Where(row => !row.Control.Hidden)];
        // Each list has its own serials. Including its row ID also carries
        // the full owner chain down to editors in nested lists.
        var prefix = $"{owner?.Id ?? fallbackId}.list.{serial}.";
        foreach (var row in Rows)
        {
            row.IdPrefix = prefix;
            row.OwningList = owner;
        }
        Grip = $"grip.{serial}";
        Toggle = $"open.{serial}";
        Remove = $"remove.{serial}";
        Title = TitleMember(item, titleFrom);
    }

    public object Item { get; }
    public Row[] Rows { get; }
    public string Grip { get; }
    public string Toggle { get; }
    public string Remove { get; }

    /// <summary>The string member shown as the title, or null for "Item n".</summary>
    public MemberBinding? Title { get; }

    /// <summary>"Item 3", kept until the item moves.</summary>
    public string Fallback { get; set; } = "";

    public bool Open { get; set; }

    /// <summary>Where its line was drawn last frame (for dragging).</summary>
    public float Top { get; set; }

    private static MemberBinding? TitleMember(object item, string? name)
    {
        foreach (var candidate in name is null ? ["Name", "Title"] : new[] { name })
            if (MemberBinding.Find(item, candidate) is { Type: var type, ReadProblem: null } binding && type == typeof(string))
                return binding;
        if (name is not null)
            throw new InvalidOperationException($"TitleFrom = \"{name}\", but {item.GetType().Name} has no public string member called {name}.");
        return null;
    }
}
