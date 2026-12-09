using System;
using System.Threading;

namespace Laniakea.Bridge;

// The callback queue for Poll, a full queue to the menu, and losing the menu.
public sealed partial class LaniakeaLink
{
    // Callbacks wait here for Poll. A plugin that never polls must not grow
    // memory without end: past MaxQueuedCallbacks the oldest one is dropped.
    private void Queue(Action callback)
    {
        _callbacks.Enqueue(callback);
        while (_callbacks.Count > MaxQueuedCallbacks && _callbacks.TryDequeue(out _)) Interlocked.Increment(ref _droppedCallbacks);
    }

    // Publish or Note found the queue to the menu full (the menu stopped reading): said once per connection.
    private void QueueFull() => Warn("queue", $"The menu isn't reading: {OutgoingLimit} lines are waiting, so this Publish or Note and the next ones are dropped. " +
        "Values that are published again (every frame) catch up once it reads.");

    // The menu is gone: every setting goes back to its fallback (default-safe), and the game is told once.
    private void Lose()
    {
        lock (_gate) _values.Clear();
        _menuOpen = false;
        while (_outgoing.TryTake(out _)) { }
        if (!_connected) return;
        _connected = false;
        Say("The menu went away (closed, panic key or crash): every Get returns its fallback until it is back.");
        Queue(() => MenuLost?.Invoke());
    }
}
