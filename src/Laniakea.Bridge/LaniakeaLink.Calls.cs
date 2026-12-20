using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Laniakea.Bridge;

// What the game calls: read settings, handle buttons, publish, poll.
public sealed partial class LaniakeaLink
{
    /// <summary>
    /// A setting as text ("true", "42.5", "Red"), or null when the menu isn't
    /// connected or has no such setting (reported once to <see cref="Log"/>).
    /// </summary>
    public string? Get(string name) => Lookup(name, "Get");

    /// <summary>
    /// A <c>[Keybind]</c> as its key's name and mode, or <paramref name="fallback"/>
    /// while the menu isn't connected or has no such bind.
    /// <code>var aim = link.GetBind("AimKey", new LinkBind("None", LinkBindMode.Off));
    /// if (aim.Mode == LinkBindMode.Always || (aim.Mode == LinkBindMode.Hold &amp;&amp; IsDown(aim.Key))) ...</code>
    /// </summary>
    public LinkBind GetBind(string name, LinkBind fallback = default)
    {
        if (Lookup(name, "GetBind") is not { } text) return fallback;
        if (LinkBind.TryParse(text, out var bind)) return bind;
        CannotConvert("GetBind", name, nameof(LinkBind), text);
        return fallback;
    }

    /// <summary>
    /// Runs <paramref name="action"/> (inside <see cref="Poll"/>) when the menu's button
    /// <paramref name="name"/> is pressed. Dispose the result to stop.
    /// </summary>
    public IDisposable On(string name, Action action)
    {
        if (action is null) throw new ArgumentNullException(nameof(action));
        var registration = new ButtonSubscription(this, name, action);
        lock (_gate)
        {
            if (!_buttons.TryGetValue(name, out var list)) _buttons[name] = list = new List<ButtonSubscription>();
            list.Add(registration);
        }

        return registration;
    }

    private sealed class ButtonSubscription(LaniakeaLink link, string name, Action listener) : IDisposable
    {
        private Action? _listener = listener;

        public void Run() => Volatile.Read(ref _listener)?.Invoke();

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _listener, null) is null) return;
            lock (link._gate)
            {
                if (link._buttons.TryGetValue(name, out var list) && list.Remove(this) && list.Count == 0)
                    link._buttons.Remove(name);
            }
        }
    }

    /// <summary>
    /// Asks the menu to change a setting. The menu applies it like its own code would
    /// (kept in range, saved). If the value changes, the menu sends it back asynchronously.
    /// <see cref="Get{T}"/> returns the latest received value; <see cref="Poll"/> dispatches
    /// <see cref="Changed"/> callbacks. Setting the current value is not acknowledged separately.
    /// Dropped while not connected. A refusal (no such setting, a value that doesn't
    /// fit, or the menu turned this off) is written to <see cref="Log"/> once per name.
    /// </summary>
    public void Set(string name, object? value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (_readySession is not { } session || !CheckName(name, "Set")) return;
        Send(session, Wire.Line(Wire.Put, name, Values.Format(value)), "Set", name);
    }

    /// <summary>
    /// Sends a live value to the menu (read there with <c>menu.Bridge.Value</c>). Dropped while not connected.
    /// A value over 1 MB as text is not sent (the menu would drop the connection); <see cref="Log"/> says so once per name.
    /// </summary>
    public void Publish(string name, object? value)
    {
        if (_readySession is { } session && CheckName(name, "Publish"))
            Send(session, Wire.Line(Wire.Publish, name, Values.Format(value)), "Publish", name, name);
    }

    /// <summary>Shows a notification in the menu. Dropped while not connected, and when the text is over 1 MB.</summary>
    public void Note(string text, LinkNotice kind = LinkNotice.Info)
    {
        if (_readySession is { } session) Send(session, Wire.Line(Wire.Note, kind.ToString(), text), "Note", null);
    }

    private bool CheckName(string name, string call)
    {
        if (LineFramer.ValidName(name)) return true;
        Warn("invalid-name:" + call, call + ": a bridge setting name is empty or too long.");
        return false;
    }

    // One line for the menu, unless it is longer than the menu takes. The warning's
    // texts are built only when there is something to warn about.
    private void Send(Session session, string line, string call, string? name, string? latestKey = null)
    {
        if (LineFramer.TooLong(line) is var bytes and > 0)
        {
            var key = name is null ? "too-long:" + call : "too-long:" + call + ":" + name;
            Warn(key, $"{(name is null ? call : call + "(\"" + name + "\")")}: the text is {bytes / 1024} KB, more than the bridge's {LineFramer.MaxLineBytes / 1024} KB line limit, so it isn't sent.");
            return;
        }

        lock (_gate)
        {
            if (!ReferenceEquals(_readySession, session) || session.Outgoing.TryAdd(line, latestKey)) return;
        }

        QueueFull();
    }

    /// <summary>
    /// Runs a batch of at most 256 waiting callbacks on this thread. Each poll
    /// starts at least one callback if work is queued, then yields once about
    /// 4 ms have elapsed; a running callback is never preempted. Call every frame
    /// from the game's update loop. A callback that throws is
    /// reported to <see cref="CallbackFailed"/> and never breaks the poll loop.
    /// A setting that changed several times since the last call is reported once,
    /// with its newest value. At most 10,000 callbacks wait between calls; past that
    /// log lines are dropped first, then the oldest button presses, then the oldest
    /// changes. If only connection and visibility transitions remain, the oldest
    /// transitions go first, keeping the latest state. The next call says how
    /// many were dropped to <see cref="Log"/>. Pending (not already dequeued) button and change callbacks from a disconnected menu are discarded.
    /// Settings are eventually consistent: <see cref="Get{T}"/> ends on the menu's newest value, but an
    /// intermediate value may be skipped. A button press runs at most once; one lost with the connection
    /// is not run later.
    /// </summary>
    public void Poll()
    {
        var started = Stopwatch.GetTimestamp();
        var dropped = Interlocked.Exchange(ref _droppedCallbacks, 0);
        if (dropped > 0)
            Deliver(Log, $"Poll wasn't called for a while: {dropped} callbacks (log lines first, then the oldest presses, changes and connection or visibility events) were dropped.");
        for (var i = 0; i < 256 && (i == 0 || Stopwatch.GetTimestamp() - started < Stopwatch.Frequency / 250)
             && NextCallback() is { } callback; i++)
            RunCallback(callback);
    }

    // One callback; one that throws goes to CallbackFailed and never breaks the poll loop.
    private void RunCallback(Action callback)
    {
        try
        {
            callback();
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
    }

    /// <summary>
    /// Disconnects and stops reconnecting. Waits up to two seconds for the link's
    /// threads to end, so a plugin that is reloaded (hot reload) leaves none behind.
    /// Safe to call twice, and from a callback in <see cref="Poll"/>.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        _current?.Dispose(); // ends a blocked read: the menu sees the game go
        if (Thread.CurrentThread != _thread) _thread.Join(DisposeWaitMilliseconds);
        if (!_thread.IsAlive) _stop.Dispose(); // its wait handle (the reconnect wait made one)
    }

    private const int DisposeWaitMilliseconds = 2000;
    private int _disposed;
}
