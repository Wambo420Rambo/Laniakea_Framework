using Laniakea.Bridge;

namespace Laniakea;

// The game asks the menu to change a setting ("put"); the menu applies it or says no.
public sealed partial class LaniakeaBridge
{
    /// <summary>
    /// True (the default): the game may change settings with <c>link.Set(name, value)</c>
    /// on a compatible bridge. The change is applied on the menu
    /// thread like <c>menu.Set</c>: kept in range, reported as <see cref="ChangeReason.Game"/>,
    /// saved, and sent back to the game. A setting the menu shows as locked
    /// (its <c>EnableIf</c> is false) is refused like the user's own click would be.
    /// False: every such request is refused. A refusal is a WARN line in
    /// <c>menu.Log</c> and in the game's log, with the reason.
    /// </summary>
    public bool AllowGameChanges { get; set; } = true;

    // Names with a "put" waiting for the menu thread, and the newest value asked for each.
    private readonly Dictionary<(BridgeServer.Session Session, string Name), string> _puts = new();
    private const int PendingChangeByteLimit = 4 * 1024 * 1024;
    private long _putBytes;

    // Pipe thread: the game asked for a change. Applied (or refused) between frames.
    // A game that sets a value every frame faster than the menu draws queues one
    // piece of work per name, not per line: the newest value wins, as with Publish.
    private void Put(BridgeServer.Session session, string name, string text)
    {
        if (!LineFramer.ValidName(name)) return;
        var key = (session, name);
        lock (_puts)
        {
            var waiting = _puts.TryGetValue(key, out var previous);
            var bytes = LineFramer.RetainedBytes(text) + (waiting
                ? -LineFramer.RetainedBytes(previous!) : LineFramer.RetainedBytes(name));
            if ((!waiting && _puts.Count >= MaxTracked) || _putBytes + bytes > PendingChangeByteLimit)
            {
                if (WarnOnce("cap:puts"))
                    _hooks.Log.Warn($"Bridge \"{Name}\": the pending change limit was reached; extra data is ignored.");
                return;
            }

            _puts[key] = text;
            _putBytes += bytes;
            if (waiting) return;
        }

        _hooks.Post(() =>
        {
            string latest;
            lock (_puts)
            {
                if (!_puts.Remove(key, out latest!)) return;
                _putBytes -= LineFramer.RetainedBytes(name) + LineFramer.RetainedBytes(latest);
            }
            if (_server.IsCurrent(session)) Apply(name, latest);
        });
    }

    private void ReleasePuts(BridgeServer.Session session)
    {
        lock (_puts)
        {
            foreach (var key in _puts.Keys.Where(key => ReferenceEquals(key.Session, session)).ToArray())
            {
                _putBytes -= LineFramer.RetainedBytes(key.Name) + LineFramer.RetainedBytes(_puts[key]);
                _puts.Remove(key);
            }
        }
    }

    // Menu thread.
    private void Apply(string name, string text)
    {
        string? problem;
        try
        {
            problem = AllowGameChanges
                ? _hooks.Put(name, text)
                : "this menu doesn't let the game change settings (AllowGameChanges is off)";
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A user getter, setter or converter may throw. Report the failed
            // request without leaking the exception's possibly private text.
            problem = "the menu's setting handler failed";
        }
        if (problem is null) return;
        if (WarnOnce("put:" + name + ":" + problem)) // once per name and reason, so a new reason still shows
            _hooks.Log.Warn($"Bridge \"{Name}\": the game asked to set \"{name}\" to \"{Short(text)}\", but {problem}.");
        Send(Wire.Line(Wire.Refused, name, problem));
    }

    private static string Short(string text) => text.Length <= 60 ? text : text[..57] + "...";
}
