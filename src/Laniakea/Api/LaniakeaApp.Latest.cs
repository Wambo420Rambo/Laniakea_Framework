namespace Laniakea;

// Set(s => s.Fov, value) and Set("Fov", value) from a game loop: while one change to a
// setting waits for the menu thread, a newer one replaces it instead of queueing behind
// it, so a caller that sets a value every frame never grows the queue. An
// unkeyed change splits the coalescing window: it may read or write any setting.
public sealed partial class LaniakeaApp<TSettings>
{
    private sealed class PendingChange(Action change)
    {
        public Action Change = change;
    }

    private readonly Lock _pendingGate = new();
    private readonly Dictionary<object, PendingChange> _pending = new(ReferenceEqualityComparer.Instance);
    private int _pendingCount;

    /// <summary>Keyed changes waiting for the menu thread, across all coalescing windows. For tests.</summary>
    internal int PendingChanges
    {
        get
        {
            lock (_pendingGate) return _pendingCount;
        }
    }

    private void OnMenuThreadLatest(object key, Action change) => OnMenuThread(change, key);

    // Both inserting a slot and breaking the coalescing window must be ordered
    // with insertion into the lifecycle queue. Never run user code under this lock.
    private bool TryQueueChange(Action change, object? key)
    {
        lock (_pendingGate)
        {
            // A bounded shutdown drain can discard slots that will never run.
            // Never replace a discarded slot with a late caller's new edit.
            if (_life.Drained)
            {
                _pending.Clear();
                _pendingCount = 0;
                return false;
            }

            if (key is null)
            {
                if (!_life.TryQueue(() => ApplyChange(change))) return false;
                _pending.Clear(); // earlier queued slots still run, but cannot be replaced
                return true;
            }

            if (_pending.TryGetValue(key, out var waiting))
            {
                waiting.Change = change;
                return true;
            }

            var slot = new PendingChange(change);
            if (!_life.TryQueue(() =>
            {
                Action newest;
                lock (_pendingGate)
                {
                    newest = slot.Change;
                    // A barrier may have made a newer slot for this same setting.
                    if (_pending.TryGetValue(key, out var current) && ReferenceEquals(current, slot))
                        _pending.Remove(key);
                    _pendingCount--;
                }

                ApplyChange(newest);
            })) return false;

            _pending.Add(key, slot);
            _pendingCount++;
            return true;
        }
    }
}
