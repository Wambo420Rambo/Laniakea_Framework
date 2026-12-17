namespace Laniakea;

// Set(s => s.Fov, value) and Set("Fov", value) from a game loop: while one change to a
// setting waits for the menu thread, a newer one replaces it instead of queueing behind
// it, so a caller that sets a value every frame never grows the queue.
public sealed partial class LaniakeaApp<TSettings>
{
    private sealed class PendingChange(Action change)
    {
        public Action Change = change;
    }

    private readonly Lock _pendingGate = new();
    private readonly Dictionary<object, PendingChange> _pending = new(ReferenceEqualityComparer.Instance);

    /// <summary>Changes waiting for the menu thread, one per setting. For tests.</summary>
    internal int PendingChanges
    {
        get
        {
            lock (_pendingGate) return _pending.Count;
        }
    }

    // The newest change for setting `key` runs where the first one was queued.
    private void OnMenuThreadLatest(object key, Action change)
    {
        PendingChange slot;
        lock (_pendingGate)
        {
            if (_pending.TryGetValue(key, out var waiting))
            {
                waiting.Change = change;
                return;
            }

            _pending[key] = slot = new PendingChange(change);
        }

        OnMenuThread(() =>
        {
            Action newest;
            lock (_pendingGate)
            {
                newest = slot.Change;
                _pending.Remove(key);
            }

            newest();
        });
    }
}
