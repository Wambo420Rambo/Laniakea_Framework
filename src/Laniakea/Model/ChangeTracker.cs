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
    // A copy made before the menu owns the settings: handed out, but remade whole at the next refresh.
    private bool _provisional;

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

    // Internal consumers can publish composite settings after the full batch,
    // without synthesizing public Changed events or extra history entries.
    internal event Action<IReadOnlyList<SettingChange>>? Settled;

    /// <summary>Goes up by one for every setting that changes.</summary>
    public long Version => Interlocked.Read(ref _version);

    private long _publishedVersion;
    public long PublishedVersion => Interlocked.Read(ref _publishedVersion);

    public bool CanSnapshot => _createCopy is not null;

    /// <summary>A copy exists, so <see cref="Snapshot"/> returns it without copying on the caller's thread.</summary>
    public bool HasSnapshot => _snapshot is not null;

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
                // _dirty belongs to the menu thread (CollectValue, RefreshSnapshot): not cleared here.
                // Rows left in it are harmless, since _observed makes the next refresh copy everything.
                _snapshot = Copy();
                _snapshotStale = false;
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
            if (_snapshot is null || _observed || _provisional)
                _snapshot = Copy();
            else
                foreach (var row in _dirty) CopyRow(row, _snapshot);
            _observed = _provisional = false;
            Interlocked.Exchange(ref _publishedVersion, Version);
        }
        _dirty.Clear();
        _snapshotStale = false;
    }

    /// <summary>
    /// A first copy for <see cref="Snapshot"/> to return before any refresh (taken at Create).
    /// It stays stale, so the next <see cref="RefreshSnapshot"/> copies everything again:
    /// code may change the settings directly before the menu starts.
    /// </summary>
    public void TakeProvisionalSnapshot()
    {
        if (_createCopy is null) return;
        lock (_snapshotGate)
        {
            if (_snapshot is not null) return;
            _snapshot = Copy();
            _provisional = true;
            _snapshotStale = true;
        }
    }

    private object Copy()
    {
        var copy = _createCopy!();
        foreach (var row in _roots) CopyRow(row, copy);
        return copy;
    }

    private void CopyRow(Row row, object copy)
    {
        if (row.Member!.TargetOrNull is null) return; // its nested object is null: the copy keeps its own
        if (_slots[row].CopyScalar(copy)) return;
        var member = row.Member!;
        var target = member.For(copy);
        if (member.Get() is null)
            target.Set(null);
        else
            row.Control.Load(target, row.Control.Save(member));
    }
}
