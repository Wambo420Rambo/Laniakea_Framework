namespace Laniakea.Model;

/// <summary>
/// The last changes, newest last, for Ctrl+Z. One entry per check that found
/// changes (a config load is one entry). Repeated changes to the same single
/// row close together (a slider drag) are one entry that keeps the first value.
/// Each undo leaves a redo entry (Ctrl+Y) holding the values it replaced; a new
/// edit, reset or config clears the redo entries, as in any editor.
/// </summary>
internal sealed class UndoHistory
{
    public const int Capacity = 32;
    private const long MergeMilliseconds = 1000;

    private readonly List<Entry> _entries = [];
    private readonly List<Entry> _redo = [];

    // An entry put back by undo or redo never merges with the user's next edit.
    internal readonly record struct KeyEdit(Key Key);

    private const long NoMerge = long.MinValue / 2;

    internal sealed class Entry(Row[] rows, object?[] before, long at)
    {
        public Row[] Rows { get; } = rows;
        public object?[] Before { get; } = before;
        public long At { get; set; } = at;
    }

    public int Count => _entries.Count;

    /// <summary>How many undone steps Ctrl+Y can bring back.</summary>
    public int RedoCount => _redo.Count;

    /// <summary>Adds an entry. <paramref name="merge"/> false (a Reset) always starts a new one, so Ctrl+Z takes back just that.</summary>
    public void Record(List<(Row Row, SettingChange Change)> changes, long now, bool merge = true)
    {
        merge &= _redo.Count == 0 && changes[0].Change.HotkeyRow is null;
        _redo.Clear();
        if (merge && changes.Count == 1 && _entries.Count > 0)
        {
            var last = _entries[^1];
            if (last.Rows.Length == 1 && last.Rows[0] == changes[0].Row && now - last.At < MergeMilliseconds)
            {
                last.At = now;
                return;
            }
        }

        var rows = new Row[changes.Count];
        var before = new object?[changes.Count];
        for (var i = 0; i < changes.Count; i++)
        {
            rows[i] = changes[i].Row;
            before[i] = Previous(changes[i].Change);
        }

        Add(_entries, new Entry(rows, before, merge ? now : NoMerge));
    }

    private static object? Previous(SettingChange change) =>
        change.HotkeyRow is null
            ? (object?)change.OldMembership ?? (object?)change.OldSnapshot ?? change.OldValue
            : new KeyEdit((Key)change.OldValue!);

    /// <summary>The values an undo (or redo) replaced, from the changes it reported; null when it changed nothing.</summary>
    public static Entry? From(IReadOnlyList<SettingChange> changes)
    {
        var rows = new List<Row>(changes.Count);
        var before = new List<object?>(changes.Count);
        foreach (var change in changes)
        {
            if (change.OldMembership is null && change.OldSnapshot is { CanRestore: false }) return null;
            if ((change.Row ?? change.HotkeyRow) is not { } row) continue;
            rows.Add(row);
            before.Add(Previous(change));
        }

        return rows.Count == 0 ? null : new Entry([.. rows], [.. before], NoMerge);
    }

    /// <summary>After an undo: what it replaced, for Ctrl+Y.</summary>
    public void PushRedo(Entry entry) => Add(_redo, entry);

    /// <summary>After a redo: what it replaced, for Ctrl+Z again. Unlike <see cref="Record"/> it keeps the other redo entries.</summary>
    public void PushUndo(Entry entry) => Add(_entries, entry);

    /// <summary>Takes the newest redo entry off, or null if there is none.</summary>
    public Entry? PopRedo()
    {
        if (_redo.Count == 0) return null;
        var last = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        return last;
    }

    /// <summary>Drops the redo entries: something other than undo and redo changed the settings.</summary>
    public void ClearRedo() => _redo.Clear();

    private static void Add(List<Entry> list, Entry entry)
    {
        if (list.Count == Capacity) list.RemoveAt(0);
        list.Add(entry);
    }

    /// <summary>Takes the newest entry off, or null if there is none.</summary>
    public Entry? Pop()
    {
        if (_entries.Count == 0) return null;
        var last = _entries[^1];
        _entries.RemoveAt(_entries.Count - 1);
        return last;
    }

    public void Clear()
    {
        _entries.Clear();
        _redo.Clear();
    }
}
