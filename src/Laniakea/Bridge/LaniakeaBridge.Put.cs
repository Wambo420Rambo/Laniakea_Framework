using Laniakea.Bridge;

namespace Laniakea;

// Protocol 3: the game asks the menu to change a setting ("put"); the menu applies it or says no.
public sealed partial class LaniakeaBridge
{
    private volatile int _protocol = Wire.Protocol;

    /// <summary>
    /// True (the default): the game may change settings with <c>link.Set(name, value)</c>
    /// (a <c>Laniakea.Bridge</c> of protocol 3 or newer). The change is applied on the menu
    /// thread like <c>menu.Set</c>: kept in range, reported as <see cref="ChangeReason.Game"/>,
    /// saved, and sent back to the game. A setting the menu shows as locked
    /// (its <c>EnableIf</c> is false) is refused like the user's own click would be.
    /// False: every such request is refused. A refusal is a WARN line in
    /// <c>menu.Log</c> and in the game's log, with the reason.
    /// </summary>
    public bool AllowGameChanges { get; set; } = true;

    // Names with a "put" waiting for the menu thread, and the newest value asked for each (F3).
    private readonly Dictionary<string, string> _puts = new(StringComparer.Ordinal);

    // Pipe thread: the game asked for a change. Applied (or refused) between frames.
    // A game that sets a value every frame faster than the menu draws queues one
    // piece of work per name, not per line: the newest value wins, as with Publish.
    private void Put(string name, string text)
    {
        lock (_puts)
        {
            if (_puts.ContainsKey(name))
            {
                _puts[name] = text; // already queued: it will apply this value
                return;
            }

            if (_puts.Count >= MaxTracked)
            {
                if (WarnOnce("cap:puts"))
                    _hooks.Log.Warn($"Bridge \"{Name}\": over {MaxTracked} different settings asked for at once; the others are ignored.");
                return;
            }

            _puts[name] = text;
        }

        _hooks.Post(() =>
        {
            string latest;
            lock (_puts)
                if (!_puts.Remove(name, out latest!)) return;
            Apply(name, latest);
        });
    }

    // Menu thread.
    private void Apply(string name, string text)
    {
        var problem = AllowGameChanges
            ? _hooks.Put(name, text)
            : "this menu doesn't let the game change settings (AllowGameChanges is off)";
        if (problem is null) return;
        if (WarnOnce("put:" + name + ":" + problem)) // once per name and reason, so a new reason still shows
            _hooks.Log.Warn($"Bridge \"{Name}\": the game asked to set \"{name}\" to \"{Short(text)}\", but {problem}.");
        Send(Wire.Line(Wire.Refused, name, problem));
    }

    private static string Short(string text) => text.Length <= 60 ? text : text[..57] + "...";
}
