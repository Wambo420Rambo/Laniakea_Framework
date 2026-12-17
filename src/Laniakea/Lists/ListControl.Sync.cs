namespace Laniakea.Lists;

internal sealed partial class ListControl<T>
{
    // Check list order and nulls in the same pass on steady search frames.
    // If even one entry is null, only the normal drawing path may repair it.
    private bool TrySyncForSearch(List<T>? list)
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; i < count; i++)
        {
            var item = list![i];
            if (item is null) return false;
            if (same && !ReferenceEquals(_entries[i].Item, item)) same = false;
        }
        if (!same) Sync(list);
        return true;
    }

    // Matches the entries to the list; builds rows only for new items. Returns true if a null item was replaced.
    private bool Sync(List<T>? list)
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; same && i < count; i++) same = ReferenceEquals(_entries[i].Item, list![i]);
        if (same) return false;

        var replaced = false;
        var kept = new Dictionary<object, ListEntry>(ReferenceEqualityComparer.Instance);
        _entries.Clear();
        for (var i = 0; i < count; i++)
        {
            if (list![i] is null) { list[i] = New(); replaced = true; }
            var item = (object)list[i]!;
            if (!_byItem.TryGetValue(item, out var entry)) entry = new ListEntry(item, _serial++, _titleFrom) { Open = _openNew };
            entry.Fallback = $"Item {i + 1}";
            kept[item] = entry;
            _entries.Add(entry);
        }

        _byItem.Clear();
        foreach (var (item, entry) in kept) _byItem[item] = entry;
        _itemRows.Clear();
        foreach (var entry in _entries)
            foreach (var row in entry.Rows)
                _itemRows.Add(row);
        _openNew = false;
        return replaced;
    }
}
