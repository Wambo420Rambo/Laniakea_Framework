namespace Laniakea.Model;

// One CheckAndSettle's memory: what it reported, and the rows an OnChange moved on after that.
internal sealed partial class ChangeTracker
{
    // Object references may have been mutated since they were reported.
    // Compare the JSON snapshots already captured by the change slots.
    private readonly record struct SettledValue(object? Value, ControlSnapshot? Snapshot)
    {
        public bool Matches(SettledValue other) =>
            Snapshot is { } snapshot
                ? other.Snapshot is { } state && snapshot.Json == state.Json
                : other.Snapshot is null && Equals(Value, other.Value);
    }

    // What one CheckAndSettle has reported so far, and the rows that moved on since.
    private sealed class Settle
    {
        public readonly Dictionary<(Row Row, bool Hotkey), SettledValue> Reported = [];
        public Dictionary<(Row Row, bool Hotkey), SettledValue>? Late;
    }

    // One change per late row whose end value differs from the value last reported.
    private List<SettingChange> ReportFinal(ChangeReason reason, Settle settle, Dictionary<(Row Row, bool Hotkey), SettledValue> late)
    {
        var final = new List<SettingChange>(late.Count);
        foreach (var ((row, hotkey), now) in late)
        {
            var reported = settle.Reported[(row, hotkey)];
            if (reported.Matches(now)) continue; // back where it was reported (A → B → A → B)
            var name = hotkey ? row.Member!.Name + ".hotkey" : row.Member!.Name;
            var before = reported.Snapshot is { } snapshot ? snapshot.DetachedValue(row.Control) : reported.Value;
            final.Add(new SettingChange(name, before, now.Value, reason)
                { Row = hotkey ? null : row, HotkeyRow = hotkey ? row : null, OldSnapshot = reported.Snapshot });
        }

        if (final.Count == 0) return final;
        Interlocked.Add(ref _version, final.Count);
        _snapshotStale = true;
        foreach (var change in final) Notify(change);

        return final;
    }

    // True the first time a row is reported in this settle. A row that changes again
    // afterwards isn't reported again (that could cycle) but remembered as late.
    private static bool Report(Settle settle, (Row Row, bool Hotkey) key, object? now, ControlSnapshot? snapshot = null)
    {
        var value = new SettledValue(now, snapshot);
        if (settle.Reported.TryAdd(key, value)) return true;
        (settle.Late ??= [])[key] = value;
        return false;
    }
}
