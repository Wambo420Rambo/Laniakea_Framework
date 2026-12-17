namespace Laniakea.Model;

/// <summary>
/// Notices which of the developer's settings changed, whatever changed them,
/// and reports each change once: calls the row's <c>OnChange</c>, raises
/// <see cref="Changed"/>, counts it, and marks the <see cref="Snapshot"/> stale.
/// A user edit only checks the rows that reported it, and values (numbers,
/// bools, vectors, enums, strings) are compared without JSON or boxing, so a
/// slider drag costs next to nothing. Objects edited in place are compared
/// through their saved JSON, only when their row is checked.
/// </summary>
internal sealed partial class ChangeTracker
{
    private readonly Dictionary<Row, ChangeSlot> _slots = [];
    private readonly Dictionary<Row, Key> _hotkeys = [];
    private readonly Func<object>? _createCopy;
    private long _version;
    private volatile object? _snapshot;
    private volatile bool _snapshotStale = true;
    // An unobserved copy can be updated in place until the first reader claims it.
    private readonly object _snapshotGate = new();
    private readonly HashSet<Row> _dirty = [];
    private readonly HashSet<Row> _roots;
    private bool _observed;

    /// <param name="rows">The developer's rows; buttons, labels and separators have no value slot.</param>
    /// <param name="createCopy">Makes a new settings object for <see cref="Snapshot"/>, or null if the class can't.</param>
    public ChangeTracker(IEnumerable<Row> rows, Func<object>? createCopy)
    {
        _createCopy = createCopy;
        foreach (var row in rows) Track(row);
        _roots = [.. _slots.Keys];
    }

    /// <summary>Starts watching a row made later (a list item's rows).</summary>
    public void Track(Row row)
    {
        if (row.Member is null) return;
        if (row.Control.Saved) _slots[row] = ChangeSlot.For(row);
        if (row.Hotkey is not null) _hotkeys[row] = row.Hotkey.Key;
    }

    /// <summary>Stops watching a row whose list item was removed.</summary>
    public void Untrack(Row row)
    {
        _slots.Remove(row);
        _hotkeys.Remove(row);
    }

    /// <summary>Where an error in <c>OnChange</c> or a <see cref="Changed"/> handler goes; null: it is thrown.</summary>
    public Action<string, Exception>? Fault { get; set; }

    /// <summary>Raised once per changed setting, after its <c>OnChange</c> method.</summary>
    public event Action<SettingChange>? Changed;

    /// <summary>Goes up by one for every setting that changes.</summary>
    public long Version => Interlocked.Read(ref _version);

    private long _publishedVersion;
    public long PublishedVersion => Interlocked.Read(ref _publishedVersion);

    public bool CanSnapshot => _createCopy is not null;

    /// <summary>
    /// A copy of the settings. Safe from any thread: while the menu runs, a
    /// stale copy is only remade on the render thread (<see cref="RefreshSnapshot"/>),
    /// so callers get the last consistent copy until the next frame ends.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings class has no public parameterless constructor.</exception>
    public object Snapshot()
    {
        if (_createCopy is null)
            throw new InvalidOperationException(
                "The settings class has no public parameterless constructor, so Laniakea UI can't copy it. Add one to use Snapshot().");

        lock (_snapshotGate)
        {
            _observed = true;
            if (_snapshot is null)
            {
                _snapshot = Copy();
                _snapshotStale = false;
                _dirty.Clear();
            }
            return _snapshot;
        }
    }

    // A copy already handed to a reader stays immutable. Between reads only
    // update dirty rows in our private copy. Publish at each frame boundary.
    public void RefreshSnapshot(bool force = false)
    {
        if (_createCopy is null) return;
        if (!_snapshotStale)
        {
            if (PublishedVersion != Version) Interlocked.Exchange(ref _publishedVersion, Version); // rebind
            return;
        }
        lock (_snapshotGate)
        {
            if (_snapshot is null || _observed)
                _snapshot = Copy();
            else
                foreach (var row in _dirty) CopyRow(row, _snapshot);
            _observed = false;
            Interlocked.Exchange(ref _publishedVersion, Version);
        }
        _dirty.Clear();
        _snapshotStale = false;
    }

    /// <summary>The last changes, for Ctrl+Z. Loading the file and undoing aren't recorded.</summary>
    public UndoHistory History { get; } = new();

    /// <summary>
    /// Puts back the values from before the newest recorded change and reports
    /// them as <see cref="ChangeReason.Undo"/>. The values it replaced go on the
    /// redo list. Returns the rows it put back, or null if there was nothing to undo.
    /// </summary>
    public Row[]? Undo()
    {
        if (History.Pop() is not { } entry) return null;
        var changes = Put(entry, ChangeReason.Undo);
        if (UndoHistory.From(changes) is { } redo) History.PushRedo(redo);
        return entry.Rows;
    }

    /// <summary>
    /// Brings back what the last <see cref="Undo"/> took back and reports it as
    /// <see cref="ChangeReason.Redo"/>; Ctrl+Z then undoes it again. Returns the
    /// rows it changed, or null if there was nothing to redo.
    /// </summary>
    public Row[]? Redo()
    {
        if (History.PopRedo() is not { } entry) return null;
        var changes = Put(entry, ChangeReason.Redo);
        if (UndoHistory.From(changes) is { } undo) History.PushUndo(undo);
        return entry.Rows;
    }

    private IReadOnlyList<SettingChange> Put(UndoHistory.Entry entry, ChangeReason reason)
    {
        for (var i = entry.Rows.Length - 1; i >= 0; i--)
        {
            var row = entry.Rows[i];
            if (entry.Before[i] is UndoHistory.KeyEdit edit) row.Hotkey!.Key = edit.Key;
            else row.Control.Restore(row.Member!, entry.Before[i]);
        }

        return Check(reason, entry.Rows);
    }

    private object? _defaults;

    /// <summary>
    /// Sets <paramref name="row"/> back to the value a new settings object has,
    /// and reports it as <see cref="ChangeReason.Reset"/>. False if the class
    /// has no parameterless constructor or the row isn't tracked.
    /// </summary>
    public bool ResetRow(Row row)
    {
        if (_createCopy is null || !_slots.ContainsKey(row)) return false;
        _defaults ??= _createCopy();
        row.Control.Load(row.Member!, row.Control.Save(row.Member!.For(_defaults)));
        CheckAndSettle(ChangeReason.Reset, [row]);
        return true;
    }

    private object Copy()
    {
        var copy = _createCopy!();
        foreach (var row in _roots) CopyRow(row, copy);
        return copy;
    }

    private void CopyRow(Row row, object copy)
    {
        if (_slots[row].CopyScalar(copy)) return;
        var member = row.Member!;
        var target = member.For(copy);
        if (member.Get() is null)
            target.Set(null);
        else
            row.Control.Load(target, row.Control.Save(member));
    }
}
