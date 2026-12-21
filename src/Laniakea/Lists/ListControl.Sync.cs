namespace Laniakea.Lists;

internal sealed partial class ListControl<T>
{
    // Check list order and nulls in the same pass on steady search frames.
    // If even one entry is null, only the normal drawing path may repair it.
    private bool TrySyncForSearch(List<T>? list, Model.Row owner)
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; i < count; i++)
        {
            var item = list![i];
            if (item is null) return false;
            if (same && !ReferenceEquals(_entries[i].Item, item)) same = false;
        }
        if (!same) Sync(list, owner);
        return true;
    }

    // Matches the entries to the list; builds rows only for new items. Returns true if a null item was replaced.
    private bool Sync(List<T>? list, Model.Row? owner, string fallbackId = "")
    {
        var count = list?.Count ?? 0;
        var same = count == _entries.Count;
        for (var i = 0; same && i < count; i++) same = ReferenceEquals(_entries[i].Item, list![i]);
        if (same) return false;

        var replaced = false;
        // One object may appear at several positions. Reuse an old entry at
        // most once so each occurrence retains its own ImGui and search identity.
        var previous = new Dictionary<object, Queue<ListEntry>>(ReferenceEqualityComparer.Instance);
        foreach (var entry in _entries)
        {
            if (!previous.TryGetValue(entry.Item, out var matches)) previous[entry.Item] = matches = new();
            matches.Enqueue(entry);
        }
        _entries.Clear();
        for (var i = 0; i < count; i++)
        {
            if (list![i] is null) { list[i] = New(); replaced = true; }
            var item = (object)list[i]!;
            var entry = previous.TryGetValue(item, out var matches) && matches.TryDequeue(out var old)
                ? old : NewEntry(item, owner, fallbackId);
            entry.Fallback = $"Item {i + 1}";
            _entries.Add(entry);
        }

        _itemRows.Clear();
        foreach (var entry in _entries)
            foreach (var row in entry.Rows)
                _itemRows.Add(row);
        _openNew = false;
        return replaced;
    }

    private ListEntry NewEntry(object item, Model.Row? owner, string fallbackId)
    {
        var entry = new ListEntry(item, owner, fallbackId, _serial++, _titleFrom) { Open = _openNew };
        ReserveIn(entry.Rows); // its binds can't take the menu key
        return entry;
    }
}
