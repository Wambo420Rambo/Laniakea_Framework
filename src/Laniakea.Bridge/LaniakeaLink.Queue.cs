using System;
using System.Collections.Generic;
using System.Threading;

namespace Laniakea.Bridge;

// The callback queue for Poll, a full queue to the menu, and losing the menu.
public sealed partial class LaniakeaLink
{
    // What a waiting callback is: it decides what may be dropped when Poll isn't called.
    private enum CallbackKind
    {
        Lifecycle, // MenuConnected, MenuLost, MenuToggled: keep the newest under sustained backlog
        Changed,   // one per setting until Poll runs it, with the newest value
        Press,     // a button press: dropped after log lines
        Log,       // a Log line: dropped first
    }

    private sealed class Callback
    {
        public Callback(CallbackKind kind, Action run, string? setting = null, long bytes = 96)
        {
            Kind = kind;
            Run = run;
            Setting = setting;
            Bytes = bytes;
        }

        public CallbackKind Kind { get; }
        public Action Run { get; }
        public string? Setting { get; } // a Changed callback's setting name
        public long Bytes { get; set; }
    }

    // The newest value of a waiting Changed callback (the queue holds one per setting).
    private sealed class PendingValue
    {
        public PendingValue(string value) => Value = value;
        public string Value;
        public Callback? Owner; // the queued callback that will report it
    }

    private readonly object _queueGate = new object();
    private readonly LinkedList<Callback> _callbacks = new LinkedList<Callback>();
    private readonly Dictionary<string, PendingValue> _pendingChanges = new Dictionary<string, PendingValue>(StringComparer.Ordinal);
    private int _queuedLogs, _queuedPresses, _queuedChanges;
    private const int CallbackByteLimit = 4 * 1024 * 1024;
    private long _callbackBytes;

    private void QueueLog(string text) => Queue(new Callback(CallbackKind.Log, () => Deliver(Log, text),
        bytes: LineFramer.RetainedBytes(text)));

    // Callbacks wait here for Poll. A plugin that never polls must not grow memory
    // without end: past MaxQueuedCallbacks a log line goes first, then the oldest
    // press, then the oldest change. Only when the backlog is entirely lifecycle
    // events do we discard the oldest such transition, keeping the newest state.
    private void Queue(CallbackKind kind, Action callback) => Queue(new Callback(kind, callback));

    private void Queue(Callback callback)
    {
        lock (_queueGate)
        {
            // A lifecycle event splits the changes: one that comes after it is a new callback after it.
            if (callback.Kind == CallbackKind.Lifecycle) _pendingChanges.Clear();
            _callbacks.AddLast(callback);
            Count(callback, +1);
            TrimCallbacks();
        }
    }

    // Under _queueGate; preserve the same priorities under either limit.
    private void TrimCallbacks()
    {
        // An empty queue holds no bytes; the count check only guards DropOne against a miscount.
        while (_callbacks.Count > 0 && (_callbacks.Count > MaxQueuedCallbacks || _callbackBytes > CallbackByteLimit))
        {
            DropOne();
            Interlocked.Increment(ref _droppedCallbacks);
        }
    }

    // A setting changed: queued once until Poll runs it, which then reports the newest value.
    private void QueueChanged(string name, string value)
    {
        lock (_queueGate)
        {
            if (_pendingChanges.TryGetValue(name, out var waiting))
            {
                var delta = LineFramer.RetainedBytes(value) - LineFramer.RetainedBytes(waiting.Value);
                waiting.Value = value;
                waiting.Owner!.Bytes += delta;
                _callbackBytes += delta;
                TrimCallbacks();
                return;
            }

            var pending = new PendingValue(value);
            _pendingChanges[name] = pending;
            pending.Owner = new Callback(CallbackKind.Changed, () => DeliverChanged(name, pending.Value),
                name, LineFramer.RetainedBytes(name) + LineFramer.RetainedBytes(value));
            Queue(pending.Owner);
        }
    }

    private void QueuePress(Action press) => Queue(CallbackKind.Press, press);

    // Under _queueGate, on a nonempty queue. Preserve the latest lifecycle
    // transitions if 10,000 old transitions alone survived all other eviction.
    private void DropOne()
    {
        if (_queuedLogs == 0 && _queuedPresses == 0 && _queuedChanges == 0)
        {
            Count(_callbacks.First!.Value, -1);
            _callbacks.RemoveFirst();
            return;
        }

        var kind = _queuedLogs > 0 ? CallbackKind.Log : _queuedPresses > 0 ? CallbackKind.Press : CallbackKind.Changed;
        for (var node = _callbacks.First; node is not null; node = node.Next)
        {
            if (node.Value.Kind != kind) continue;
            _callbacks.Remove(node);
            Count(node.Value, -1);
            if (kind == CallbackKind.Changed) ForgetPending(node.Value);
            return;
        }
    }

    // A dropped Changed callback must not keep its name "waiting": the next change queues a new one.
    private void ForgetPending(Callback dropped)
    {
        if (dropped.Setting is { } name && _pendingChanges.TryGetValue(name, out var pending) && pending.Owner == dropped)
            _pendingChanges.Remove(name);
    }

    private void Count(Callback callback, int delta)
    {
        _callbackBytes += callback.Bytes * delta;
        if (callback.Kind == CallbackKind.Log) _queuedLogs += delta;
        else if (callback.Kind == CallbackKind.Press) _queuedPresses += delta;
        else if (callback.Kind == CallbackKind.Changed) _queuedChanges += delta;
    }

    // Poll: the oldest waiting callback, or null.
    private Action? NextCallback()
    {
        lock (_queueGate)
        {
            var first = _callbacks.First;
            if (first is null) return null;
            _callbacks.RemoveFirst();
            Count(first.Value, -1);
            ForgetPending(first.Value);
            return first.Value.Run;
        }
    }

    // Publish or Note found the queue to the menu full (the menu stopped reading): said once per connection.
    private void QueueFull() => Warn("queue", $"The menu isn't reading: the bridge's outgoing limit ({OutgoingLimit} lines or its memory budget) was reached. " +
        "New lines may be dropped; values published again catch up once it reads.");

    // The menu is gone: every setting goes back to its fallback (default-safe), and the game is told once.
    private void Lose()
    {
        // A Poll must not dequeue an old event after other callers see lost
        // state. Always take _gate before _queueGate; callbacks run outside both.
        lock (_gate)
        lock (_queueGate)
        {
            _values.Clear();
            _settingBytes = 0;
            _saidSettingLimit = false;
            _incomplete = false;
            _generation++;
            _menuOpen = false;
            if (_readySession is null) return;

            for (var node = _callbacks.First; node is not null;)
            {
                var next = node.Next;
                if (node.Value.Kind == CallbackKind.Press || node.Value.Kind == CallbackKind.Changed)
                {
                    Count(node.Value, -1);
                    _callbacks.Remove(node);
                }
                node = next;
            }
            _pendingChanges.Clear();
            _readySession = null;
            Say("The menu went away (closed, panic key or crash): every Get returns its fallback until it is back.");
            Queue(CallbackKind.Lifecycle, () => Deliver(MenuLost));
        }
    }
}
