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
    private const int WarningByteLimit = 2 * 1024 * 1024;
    private long _warnedBytes, _missingBytes;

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

    private void Say(string text) => QueueLog(LineFramer.Preview(text, 1024));

    // Caller holds _gate.
    private bool FirstWarning(string key)
    {
        key = LineFramer.Preview(key, LineFramer.MaxNameChars + 64);
        var bytes = LineFramer.RetainedBytes(key);
        if (_warned.Count >= MaxTracked || _warnedBytes + bytes > WarningByteLimit || !_warned.Add(key)) return false;
        _warnedBytes += bytes;
        return true;
    }

    private void Warn(string key, string text)
    {
        bool first;
        lock (_gate) first = FirstWarning(key);
        if (first) Say(text);
    }

    private void Traffic(string arrow, string line)
    {
        if (!LogTraffic || line == Wire.Beat) return;
        Say(arrow + " " + string.Join(" ", Wire.Split(line)));
    }

    // Names asked for that the menu doesn't have, each reported once per connection.
    // Kept apart from _warned so a repeated miss costs no string.
    private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);

    // A setting by name; while connected, a name the menu doesn't have is reported once.
    private string? Lookup(string name, string call)
    {
        lock (_gate)
        {
            if (_readySession is null) return null;
            if (_values.TryGetValue(name, out var entry)) return entry.Text;
            ReportMissing(name, call);
            return null;
        }
    }

    // Called under _gate.
    private void ReportMissing(string name, string call)
    {
        if (!LineFramer.ValidName(name) || _missing.Contains(name)) return;
        var bytes = LineFramer.RetainedBytes(name);
        if (_missing.Count >= MaxTracked || _missingBytes + bytes > WarningByteLimit)
        {
            if (FirstWarning("cap:missing"))
                Say($"Over {MaxTracked} different missing setting names were reported; new ones are not logged.");
            return;
        }
        _missing.Add(name);
        _missingBytes += bytes;
        Say($"{call}(\"{name}\"): the menu has no setting with that name, so the fallback is used.{Names.Hint(name, _values.Keys.ToArray())}");
    }

    private void CannotConvert(string call, string name, string type, string text, string? reason = null) =>
        Warn($"convert:{type}:{name}", $"{call}(\"{name}\"): the menu's value \"{LineFramer.Preview(text)}\" doesn't convert to {type}, so the fallback is used." +
            (reason is null ? "" : $" ({reason}; under IL2CPP the game may not contain this list type: use an array or a type the game itself uses.)"));

    private void Unhandled(string button)
    {
        string[] known;
        lock (_gate) known = _buttons.Keys.ToArray();
        Warn("press:" + button, $"The menu pressed \"{button}\", but nothing is registered with On(\"{button}\").{Names.Hint(button, known)}");
    }
}
