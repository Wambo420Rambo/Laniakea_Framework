namespace Laniakea.Model;

// Recording and replaying user edits.
internal sealed partial class ChangeTracker
{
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
        var changes = Put(entry, ChangeReason.Undo, out var rows);
        if (UndoHistory.From(changes) is { } redo) History.PushRedo(redo);
        return rows.Length == 0 ? null : rows;
    }

    /// <summary>
    /// Brings back what the last <see cref="Undo"/> took back and reports it as
    /// <see cref="ChangeReason.Redo"/>; Ctrl+Z then undoes it again. Returns the
    /// rows it changed, or null if there was nothing to redo.
    /// </summary>
    public Row[]? Redo()
    {
        if (History.PopRedo() is not { } entry) return null;
        var changes = Put(entry, ChangeReason.Redo, out var rows);
        if (UndoHistory.From(changes) is { } undo) History.PushUndo(undo);
        return rows.Length == 0 ? null : rows;
    }

    private IReadOnlyList<SettingChange> Put(UndoHistory.Entry entry, ChangeReason reason, out Row[] rows)
    {
        var applied = new List<Row>(entry.Rows.Length);
        for (var i = entry.Rows.Length - 1; i >= 0; i--)
        {
            var before = entry.Before[i];
            if (LiveHistoryRow(entry.Rows[i], before is UndoHistory.KeyEdit) is not { } row) continue;
            if (before is UndoHistory.KeyEdit edit) row.Hotkey!.Key = edit.Key;
            else Restore(row, before);
            applied.Add(row);
        }
        applied.Reverse();
        rows = [.. applied];
        return Check(reason, rows);
    }

    // Undoing a list removal can reattach the same item with freshly built
    // rows. Replay through the tracked declaration, not the retired row.
    private Row? LiveHistoryRow(Row old, bool hotkey)
    {
        if (hotkey ? _hotkeys.ContainsKey(old) : _slots.ContainsKey(old)) return old;
        if (old.Member is not { TargetOrNull: { } target } member) return null;
        Row? found = null;
        IEnumerable<Row> candidates = hotkey ? _hotkeys.Keys : _slots.Keys;
        foreach (var row in candidates)
        {
            if (row.Member is not { } candidate || !ReferenceEquals(member.Declaration, candidate.Declaration) ||
                !ReferenceEquals(target, candidate.TargetOrNull)) continue;
            if (found is not null) return null; // An ambiguous replacement is not safe to edit.
            found = row;
        }
        return found;
    }

    // A leaf edit may have been reported without re-checking its containing
    // list. Take the live baseline immediately before a config replaces it.
    internal ChangeSlot? CaptureListBeforeConfig(Row row) =>
        row.Control is Lists.IListItemSource && _slots.ContainsKey(row) ? ChangeSlot.For(row) : null;

    internal void UseListBeforeConfig(Row row, ChangeSlot? before)
    {
        if (before is not null) _slots[row] = before;
    }

    private static void Restore(Row row, object? value)
    {
        if (value is ListMembership membership)
            membership.Restore(row.Member!);
        else if (value is not ControlSnapshot snapshot)
            row.Control.Restore(row.Member!, value);
        else if (snapshot.CanRestore)
        {
            if (snapshot.Json is null) row.Control.Restore(row.Member!, null);
            else row.Control.Load(row.Member!, System.Text.Json.Nodes.JsonNode.Parse(snapshot.Json));
        }
    }

    private object? _defaults;

    /// <summary>
    /// Sets <paramref name="row"/> back to the value a new settings object has,
    /// and reports it as <see cref="ChangeReason.Reset"/>. False if the class
    /// has no parameterless constructor or the row isn't tracked.
    /// </summary>
    public bool ResetRow(Row row)
    {
        if (!_slots.ContainsKey(row) || row.Member is not { } member) return false;
        object defaults;
        if (row.OwningList is not null)
        {
            // A list item's row is bound to its item, not to the settings object:
            // its default is the same member on a new item of that class.
            if (member.RootOrNull is not { } item || !Shapes.CanCreate(item.GetType())) return false;
            _itemDefaults ??= [];
            if (!_itemDefaults.TryGetValue(item.GetType(), out defaults!))
                _itemDefaults[item.GetType()] = defaults = Shapes.Create(item.GetType());
        }
        else
        {
            if (_createCopy is null) return false;
            defaults = _defaults ??= _createCopy();
        }
        row.Control.Load(member, row.Control.Save(member.For(defaults)));
        CheckAndSettle(ChangeReason.Reset, [row]);
        return true;
    }

    private Dictionary<Type, object>? _itemDefaults;

    // One edit can cause several passes, including changes to the same row.
    // Keep the first old value of each field and of each separate hotkey.
    private IReadOnlyList<SettingChange> Record(ChangeReason reason, IReadOnlyList<SettingChange> changes)
    {
        if (changes.Count > 0 && reason is ChangeReason.User or ChangeReason.Reset or ChangeReason.Config)
        {
            var entries = new List<(Row, SettingChange)>(changes.Count);
            HashSet<(Row, bool)>? recorded = changes.Count > 1 ? [] : null;
            var complete = true;
            for (var i = 0; i < changes.Count; i++)
            {
                var change = changes[i];
                var row = change.Row ?? change.HotkeyRow!;
                if (recorded is not null && !recorded.Add((row, change.HotkeyRow is not null))) continue;
                if (change.OldMembership is null && change.OldSnapshot is { CanRestore: false })
                {
                    complete = false;
                    break;
                }
                entries.Add((row, change));
            }

            // Do not record a partial transaction or keep redo entries after a new edit.
            if (complete) History.Record(entries, Environment.TickCount64, merge: reason == ChangeReason.User);
            else History.ClearRedo();
        }

        if (changes.Count > 0)
        {
            try { Settled?.Invoke(changes); }
            catch (Exception error) when (Fault is { } fault) { fault("Publishing changed settings", error); }
        }
        return changes;
    }
}
