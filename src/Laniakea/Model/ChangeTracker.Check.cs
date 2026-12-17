namespace Laniakea.Model;

// Finding changes, reporting them, and settling the changes OnChange handlers make.
internal sealed partial class ChangeTracker
{
    /// <summary>Extra full passes after one check, so an OnChange that changes another setting is seen. A cycle stops here.</summary>
    public const int MaxSideEffectPasses = 4;

    /// <summary>
    /// Finds what changed since the last check and reports it as <paramref name="reason"/>.
    /// With <paramref name="only"/>, only those rows are looked at (the rows a user edited).
    /// </summary>
    public IReadOnlyList<SettingChange> Check(ChangeReason reason, IReadOnlyCollection<Row>? only = null) =>
        Record(reason, CheckPass(reason, only, null, false, out _));

    /// <summary>
    /// <see cref="Check"/> once, then full passes with the same reason (G7)
    /// until the changes an OnChange handler made have been reported too. A row
    /// calls its OnChange at most once per call, and an A↔B cycle stops at
    /// <see cref="MaxSideEffectPasses"/> extra passes.
    /// A row a later pass changed again after it was reported (A → B → A) gets
    /// one more change at the end, from the value last reported to the value it
    /// ends on, through <see cref="Changed"/> only (no OnChange, so no new cycle):
    /// the bridge, <c>Watch</c> and every listener end on the live value (F1).
    /// With <paramref name="valuesOnly"/>, the first pass looks at the plain
    /// value slots (plus the <paramref name="only"/> rows), skipping the object
    /// slots that would have to be JSON-serialised: a <c>Ui</c> value widget
    /// can't edit a tracked object in place, so there is nothing to miss. The
    /// settle passes, which run only when a value's OnChange touched something,
    /// are full so an object changed by a handler is still caught.
    /// </summary>
    public IReadOnlyList<SettingChange> CheckAndSettle(ChangeReason reason, IReadOnlyCollection<Row>? only = null, bool valuesOnly = false)
    {
        var settle = new Settle();
        var first = CheckPass(reason, only, settle, valuesOnly, out var hadOnChange);
        if (first.Count == 0 || !hadOnChange) return Record(reason, first);

        var all = new List<SettingChange>(first);
        var exhausted = true;
        for (var pass = 0; pass < MaxSideEffectPasses; pass++)
        {
            var next = CheckPass(reason, null, settle, false, out hadOnChange);
            all.AddRange(next);
            if (next.Count == 0 || !hadOnChange) // nothing left that could change another setting
            {
                exhausted = false;
                break;
            }
        }

        // A cycle that ran out of passes may have changed a reported row once more: look at those rows only.
        // (They are all reported already, so this only marks them late; nothing is added.)
        if (exhausted)
        {
            List<(Row Row, SettingChange Change, bool Hotkey)>? none = null;
            foreach (var key in settle.Reported.Keys.ToList())
                if (key.Hotkey) CollectHotkey(key.Row, reason, settle, ref none);
                else CollectValue(key.Row, reason, settle, ref none);
        }

        if (settle.Late is { Count: > 0 } late) all.AddRange(ReportFinal(reason, settle, late));
        return Record(reason, all);
    }

    // One edit can cause several passes, including changes to the same row.
    // Keep the first old value of each field and of each separate hotkey.
    private IReadOnlyList<SettingChange> Record(ChangeReason reason, IReadOnlyList<SettingChange> changes)
    {
        if (changes.Count > 0 && reason is ChangeReason.User or ChangeReason.Reset or ChangeReason.Config)
        {
            var entries = new List<(Row, SettingChange)>(changes.Count);
            HashSet<(Row, bool)>? recorded = changes.Count > 1 ? [] : null;
            for (var i = 0; i < changes.Count; i++)
            {
                var change = changes[i];
                var row = change.Row ?? change.HotkeyRow!;
                if (recorded is not null && !recorded.Add((row, change.HotkeyRow is not null))) continue;
                entries.Add((row, change));
            }
            History.Record(entries, Environment.TickCount64, merge: reason == ChangeReason.User);
        }

        return changes;
    }

    private List<SettingChange> CheckPass(ChangeReason reason, IReadOnlyCollection<Row>? only,
        Settle? reported, bool valuesOnly, out bool hadOnChange)
    {
        hadOnChange = false;
        List<(Row Row, SettingChange Change, bool Hotkey)>? changes = null;
        if (only is null && !valuesOnly)
        {
            foreach (var row in _slots.Keys)
                CollectValue(row, reason, reported, ref changes);
            foreach (var row in _hotkeys.Keys)
                CollectHotkey(row, reason, reported, ref changes);
        }
        else
        {
            if (only is not null)
                foreach (var row in only)
                {
                    if (_slots.ContainsKey(row)) CollectValue(row, reason, reported, ref changes);
                    if (_hotkeys.ContainsKey(row)) CollectHotkey(row, reason, reported, ref changes);
                }

            if (valuesOnly)
                foreach (var (row, slot) in _slots)
                    if (!slot.TracksObject)
                        CollectValue(row, reason, reported, ref changes);
        }

        if (changes is null) return [];
        Interlocked.Add(ref _version, changes.Count);
        if (changes.Exists(c => !c.Hotkey)) _snapshotStale = true;

        // During history replay OnChange still runs for external effects. Its
        // writes to other settings must not override the exact restored state.
        var replay = reason is ChangeReason.Undo or ChangeReason.Redo;
        var baseline = replay && changes.Exists(c => !c.Hotkey && c.Row.OnChange is not null)
            ? _slots.Keys.Select(row => (Row: row, Slot: ChangeSlot.For(row))).ToArray() : null;
        foreach (var (row, change, hotkey) in changes)
        {
            try
            {
                if (!hotkey && row.OnChange is { } onChange)
                {
                    hadOnChange = true;
                    onChange(change.NewValue);
                }
            }
            catch (Exception error) when (Fault is { } fault)
            {
                fault($"{change.Name} change handler", error);
            }

            if (!replay) Notify(change);
        }

        if (baseline is not null)
            foreach (var (row, slot) in baseline)
                if (slot.Refresh(out var before, out _)) row.Control.Restore(row.Member!, before);
        if (replay)
            foreach (var (_, change, _) in changes) Notify(change);

        var result = new List<SettingChange>(changes.Count);
        foreach (var (_, change, _) in changes) result.Add(change);
        return result;
    }

    private void Notify(SettingChange change)
    {
        foreach (var listener in Delegate.EnumerateInvocationList(Changed))
        {
            try { listener(change); }
            catch (Exception error) when (Fault is { } fault)
            {
                fault($"{change.Name} change handler", error);
            }
        }
    }

    private void CollectValue(Row row, ChangeReason reason, Settle? reported,
        ref List<(Row Row, SettingChange Change, bool Hotkey)>? changes)
    {
        if (!_slots[row].Refresh(out var before, out var now)) return;
        if (_createCopy is not null)
        {
            if (_roots.Contains(row)) _dirty.Add(row);
            else foreach (var root in _roots)
                if (root.Control is Lists.IListItemSource) _dirty.Add(root);
        }
        if (reported is not null && !Report(reported, (row, false), now)) return;
        (changes ??= []).Add((row, new SettingChange(row.Member!.Name, before, now, reason) { Row = row }, false));
    }

    // A rebind is a synthetic "<member>.hotkey" change: it raises Changed and
    // counts in Version, but calls no OnChange (whose parameter is the setting,
    // not a Key). The key itself is saved beside the value by SettingsJson.
    private void CollectHotkey(Row row, ChangeReason reason, Settle? reported,
        ref List<(Row Row, SettingChange Change, bool Hotkey)>? changes)
    {
        var hotkey = row.Hotkey!;
        var now = hotkey.Key;
        var before = _hotkeys[row];
        if (now == before) return;
        _hotkeys[row] = now;
        if (reported is not null && !Report(reported, (row, true), now)) return;
        (changes ??= []).Add((row, new SettingChange(row.Member!.Name + ".hotkey", before, now, reason) { HotkeyRow = row }, true));
    }
}
