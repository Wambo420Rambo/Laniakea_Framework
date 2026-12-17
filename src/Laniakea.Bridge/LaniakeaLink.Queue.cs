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
        public Callback(CallbackKind kind, Action run, string? setting = null)
        {
            Kind = kind;
            Run = run;
            Setting = setting;
        }

        public CallbackKind Kind { get; }
        public Action Run { get; }
        public string? Setting { get; } // a Changed callback's setting name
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

    private void Queue(Action callback) => Queue(CallbackKind.Log, callback);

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
            Count(callback.Kind, +1);
            if (_callbacks.Count > MaxQueuedCallbacks)
            {
                DropOne();
                Interlocked.Increment(ref _droppedCallbacks);
            }
        }
    }

    // A setting changed: queued once until Poll runs it, which then reports the newest value.
    private void QueueChanged(string name, string value)
    {
        lock (_queueGate)
        {
            if (_pendingChanges.TryGetValue(name, out var waiting))
            {
                waiting.Value = value;
                return;
            }

            var pending = new PendingValue(value);
            _pendingChanges[name] = pending;
            pending.Owner = new Callback(CallbackKind.Changed, () =>
            {
                string newest;
                lock (_queueGate)
                {
                    newest = pending.Value;
                    Forget(name, pending);
                }

                DeliverChanged(name, newest);
            }, name);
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
            _callbacks.RemoveFirst();
            return;
        }

        var kind = _queuedLogs > 0 ? CallbackKind.Log : _queuedPresses > 0 ? CallbackKind.Press : CallbackKind.Changed;
        for (var node = _callbacks.First; node is not null; node = node.Next)
        {
            if (node.Value.Kind != kind) continue;
            _callbacks.Remove(node);
            Count(kind, -1);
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

    // Under _queueGate: the name is no longer waiting, unless a newer callback already took it over.
    private void Forget(string name, PendingValue pending)
    {
        if (_pendingChanges.TryGetValue(name, out var current) && current == pending) _pendingChanges.Remove(name);
    }

    private void Count(CallbackKind kind, int delta)
    {
        if (kind == CallbackKind.Log) _queuedLogs += delta;
        else if (kind == CallbackKind.Press) _queuedPresses += delta;
        else if (kind == CallbackKind.Changed) _queuedChanges += delta;
    }

    // Poll: the oldest waiting callback, or null.
    private Action? NextCallback()
    {
        lock (_queueGate)
        {
            var first = _callbacks.First;
            if (first is null) return null;
            _callbacks.RemoveFirst();
            Count(first.Value.Kind, -1);
            return first.Value.Run;
        }
    }

    // Publish or Note found the queue to the menu full (the menu stopped reading): said once per connection.
    private void QueueFull() => Warn("queue", $"The menu isn't reading: {OutgoingLimit} lines are waiting, so this Publish or Note and the next ones are dropped. " +
        "Values that are published again (every frame) catch up once it reads.");

    // The menu is gone: every setting goes back to its fallback (default-safe), and the game is told once.
    private void Lose()
    {
        lock (_gate)
        {
            _values.Clear();
            _saidSettingLimit = false;
            _generation++;
            _menuOpen = false;
            if (_readySession is null) return;
            _readySession = null;
        }
        lock (_queueGate)
        {
            for (var node = _callbacks.First; node is not null;)
            {
                var next = node.Next;
                if (node.Value.Kind == CallbackKind.Press || node.Value.Kind == CallbackKind.Changed)
                {
                    Count(node.Value.Kind, -1);
                    _callbacks.Remove(node);
                }
                node = next;
            }
            _pendingChanges.Clear();
            Say("The menu went away (closed, panic key or crash): every Get returns its fallback until it is back.");
            Queue(CallbackKind.Lifecycle, () => Deliver(MenuLost));
        }
    }
}
