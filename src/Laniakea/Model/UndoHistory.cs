namespace Laniakea.Model;

/// <summary>
/// The last changes, newest last, for Ctrl+Z. One entry per check that found
/// changes (a config load is one entry). Repeated changes to the same single
/// row close together (a slider drag) are one entry that keeps the first value.
/// </summary>
internal sealed class UndoHistory
{
    public const int Capacity = 32;
    private const long MergeMilliseconds = 1000;

    private readonly List<Entry> _entries = [];

    internal sealed class Entry(Row[] rows, object?[] before, long at)
    {
        public Row[] Rows { get; } = rows;
        public object?[] Before { get; } = before;
        public long At { get; set; } = at;
    }

    public int Count => _entries.Count;

    /// <summary>Adds an entry. <paramref name="merge"/> false (a Reset) always starts a new one, so Ctrl+Z takes back just that.</summary>
    public void Record(List<(Row Row, SettingChange Change)> changes, long now, bool merge = true)
    {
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
            before[i] = changes[i].Change.OldValue;
        }

        if (_entries.Count == Capacity) _entries.RemoveAt(0);
        _entries.Add(new Entry(rows, before, now));
    }

    /// <summary>Takes the newest entry off, or null if there is none.</summary>
    public Entry? Pop()
    {
        if (_entries.Count == 0) return null;
        var last = _entries[^1];
        _entries.RemoveAt(_entries.Count - 1);
        return last;
    }

    public void Clear() => _entries.Clear();
}
