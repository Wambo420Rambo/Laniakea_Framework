using System;
using System.Collections.Generic;
using System.Linq;

namespace Laniakea.Bridge;

// What the link tells the developer: connections, and the mistakes that
// otherwise fail silently (a typo in a setting or button name, a value that
// doesn't convert).
public sealed partial class LaniakeaLink
{
    // Keys of the warnings already given since the menu connected: each is said once.
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private volatile bool _saidWaiting;

    /// <summary>
    /// Raised in <see cref="Poll"/> with a line about what the link did, or why
    /// something didn't work: waiting for the menu, connecting, the menu going
    /// away, a <c>Get</c> for a setting the menu doesn't have (with the closest
    /// name, for typos), a value that doesn't convert, a button press with no
    /// <see cref="On"/> for it. Each warning is given once per connection.
    /// <code>link.Log += line => Logger.LogInfo(line); // BepInEx</code>
    /// </summary>
    public event Action<string>? Log;

    /// <summary>
    /// When true, <see cref="Log"/> also gets every line sent ("→") and received
    /// ("←") on the pipe, heartbeats left out. Off by default: a menu with many
    /// settings sends one line each when it connects.
    /// </summary>
    public bool LogTraffic { get; set; }

    private void Say(string text) => Queue(() => Deliver(Log, text));

    private void Warn(string key, string text)
    {
        bool first;
        lock (_gate) first = _warned.Add(key);
        if (first) Say(text);
    }

    private void Traffic(string arrow, string line)
    {
        if (!LogTraffic || line == Wire.Beat) return;
        Say(arrow + " " + string.Join(" ", Wire.Split(line)));
    }

    // A setting by name; while connected, a name the menu doesn't have is reported once.
    private string? Lookup(string name, string call)
    {
        string[] known;
        lock (_gate)
        {
            if (_readySession is null) return null;
            if (_values.TryGetValue(name, out var value)) return value;
            if (_warned.Contains("get:" + name)) return null;
            known = _values.Keys.ToArray();
        }

        Warn("get:" + name, $"{call}(\"{name}\"): the menu has no setting with that name, so the fallback is used.{Names.Hint(name, known)}");
        return null;
    }

    private void CannotConvert(string call, string name, string type, string text) =>
        Warn($"convert:{type}:{name}", $"{call}(\"{name}\"): the menu's value \"{text}\" doesn't convert to {type}, so the fallback is used.");

    private void Unhandled(string button)
    {
        string[] known;
        lock (_gate) known = _buttons.Keys.ToArray();
        Warn("press:" + button, $"The menu pressed \"{button}\", but nothing is registered with On(\"{button}\").{Names.Hint(button, known)}");
    }
}
