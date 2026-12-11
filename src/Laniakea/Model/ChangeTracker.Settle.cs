namespace Laniakea.Model;

// One CheckAndSettle's memory: what it reported, and the rows an OnChange moved on after that (F1).
internal sealed partial class ChangeTracker
{
    // What one CheckAndSettle has reported so far, and the rows that moved on since.
    private sealed class Settle
    {
        public readonly Dictionary<(Row Row, bool Hotkey), object?> Reported = [];
        public Dictionary<(Row Row, bool Hotkey), object?>? Late; // the value each ended on
    }

    // One change per late row whose end value differs from the value last reported.
    private List<SettingChange> ReportFinal(ChangeReason reason, Settle settle, Dictionary<(Row Row, bool Hotkey), object?> late)
    {
        var final = new List<SettingChange>(late.Count);
        foreach (var ((row, hotkey), now) in late)
        {
            var reported = settle.Reported[(row, hotkey)];
            if (Equals(reported, now)) continue; // back where it was reported (A → B → A → B)
            var name = hotkey ? row.Member!.Name + ".hotkey" : row.Member!.Name;
            final.Add(new SettingChange(name, reported, now, reason) { Row = hotkey ? null : row });
        }

        if (final.Count == 0) return final;
        Interlocked.Add(ref _version, final.Count);
        _snapshotStale = true;
        foreach (var change in final)
        {
            try
            {
                Changed?.Invoke(change);
            }
            catch (Exception error) when (Fault is { } fault)
            {
                fault($"{change.Name} change handler", error);
            }
        }

        return final;
    }

    // True the first time a row is reported in this settle. A row that changes again
    // afterwards isn't reported again (that could cycle) but remembered as late.
    private static bool Report(Settle settle, (Row Row, bool Hotkey) key, object? now)
    {
        if (settle.Reported.TryAdd(key, now)) return true;
        (settle.Late ??= [])[key] = now;
        return false;
    }
}
