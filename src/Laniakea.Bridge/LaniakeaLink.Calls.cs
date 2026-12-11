using System;
using System.Collections.Generic;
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
    /// A setting, converted to <typeparamref name="T"/> (bool, numbers, enums,
    /// strings), or <paramref name="fallback"/> when the menu isn't connected,
    /// has no such setting, or it doesn't convert. Nested settings are "Card.Name".
    /// </summary>
    public T Get<T>(string name, T fallback = default!)
    {
        if (Lookup(name, "Get") is not { } text) return fallback;
        if (Values.TryParse(text, out T value)) return value;
        CannotConvert("Get", name, typeof(T).Name, text);
        return fallback;
    }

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
        lock (_gate)
        {
            if (!_buttons.TryGetValue(name, out var list)) _buttons[name] = list = new List<Action>();
            list.Add(action);
        }

        return new Unsubscribe(() =>
        {
            lock (_gate)
            {
                if (_buttons.TryGetValue(name, out var list) && list.Remove(action) && list.Count == 0) _buttons.Remove(name);
            }
        });
    }

    /// <summary>
    /// Asks the menu to change a setting. The menu applies it like its own code would
    /// (kept in range, saved) and sends the new value back: <see cref="Get{T}"/> and
    /// <see cref="Changed"/> show it once it has (a <see cref="Poll"/> or two later).
    /// Dropped while not connected. A refusal (no such setting, a value that doesn't
    /// fit, or the menu turned this off) is written to <see cref="Log"/> once per name.
    /// Needs a menu with protocol 3 or newer; an older one is reported to <see cref="Log"/>.
    /// </summary>
    public void Set(string name, object? value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (!_connected) return;
        if (_menuProtocol < Wire.PutProtocol)
        {
            Warn("old-menu", $"Set(\"{name}\"): the menu's bridge is older (protocol {_menuProtocol}) and can't take changes from the game. Update the menu.");
            return;
        }

        Send(Wire.Line(Wire.Put, name, Values.Format(value)), "put:" + name, $"Set(\"{name}\")");
    }

    private sealed class Unsubscribe(Action stop) : IDisposable
    {
        private Action? _stop = stop;

        public void Dispose() => Interlocked.Exchange(ref _stop, null)?.Invoke();
    }

    /// <summary>
    /// Sends a live value to the menu (read there with <c>menu.Bridge.Value</c>). Dropped while not connected.
    /// A value over 1 MB as text is not sent (the menu would drop the connection); <see cref="Log"/> says so once per name.
    /// </summary>
    public void Publish(string name, object? value)
    {
        if (_connected) Send(Wire.Line(Wire.Publish, name, Values.Format(value)), "publish:" + name, $"Publish(\"{name}\")");
    }

    /// <summary>Shows a notification in the menu. Dropped while not connected, and when the text is over 1 MB.</summary>
    public void Note(string text, LinkNotice kind = LinkNotice.Info)
    {
        if (_connected) Send(Wire.Line(Wire.Note, kind.ToString(), text), "note", "Note");
    }

    // One line for the menu, unless it is longer than the menu takes.
    private void Send(string line, string key, string call)
    {
        if (LineFramer.TooLong(line) is var bytes and > 0)
        {
            Warn("too-long:" + key, $"{call}: the text is {bytes / 1024} KB, more than the bridge's {LineFramer.MaxLineBytes / 1024} KB line limit, so it isn't sent.");
            return;
        }

        if (!_outgoing.TryAdd(line)) QueueFull();
    }

    /// <summary>
    /// Runs the callbacks that arrived since the last call, on this thread. Call
    /// it every frame from the game's update loop. A callback that throws is
    /// reported to <see cref="CallbackFailed"/> and never breaks the poll loop.
    /// A setting that changed several times since the last call is reported once,
    /// with its newest value. At most 10,000 callbacks wait between calls; past that
    /// log lines are dropped first, then the oldest button presses, then the oldest
    /// changes, and the next call says how many to <see cref="Log"/>.
    /// <see cref="MenuConnected"/>, <see cref="MenuLost"/> and <see cref="MenuToggled"/>
    /// are never dropped, so a game that pauses Poll (a loading screen) still ends on
    /// the menu's real state.
    /// </summary>
    public void Poll()
    {
        var dropped = Interlocked.Exchange(ref _droppedCallbacks, 0);
        if (dropped > 0)
            RunCallback(() => Log?.Invoke($"Poll wasn't called for a while: {dropped} callbacks (log lines first, then the oldest presses and changes) were dropped."));
        while (NextCallback() is { } callback) RunCallback(callback);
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
            try
            {
                CallbackFailed?.Invoke(error);
            }
            catch (Exception)
            {
                // A failing error handler must not stop the other callbacks either.
            }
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
