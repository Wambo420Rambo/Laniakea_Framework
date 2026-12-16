using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

// A full queue to the game: the resync after it, the handshake's ready, and the cap on game notes.
public sealed partial class LaniakeaBridge
{
    private int _resync; // 1 after a line for the game was lost: every setting goes out again once its queue drains
    private int _resyncSent; // settings of the current resync already sent (it goes out in parts, N4)
    private bool _readyPending; // menu thread: "ready" of this connection hasn't gone out yet (its queue was full, F2)
    private int _lostPresses; // button presses dropped with a full queue since the last resync (a press isn't state: it isn't sent again)

    private int _totalLost;
    private long _lastHeard;
    internal int DroppedPresses => Volatile.Read(ref _totalLost);
    internal string Status => !Connected ? "Disconnected" :
        Volatile.Read(ref _resync) != 0 ? "Syncing" : "Connected";

    internal string Diagnostics
    {
        get
        {
            var last = Interlocked.Read(ref _lastHeard);
            var age = last == 0 ? "—" : $"{(Environment.TickCount64 - last) / 1000}s";
            return $"{Name} · {Status} · Protocol {_protocol} · Last message {age} · Dropped actions {DroppedPresses}";
        }
    }

    // Ready (once per connection, and only after every line before it fitted), then whether the menu is open.
    private void SendReady()
    {
        if (_readyPending && Volatile.Read(ref _resync) == 0 && Send(Wire.Line(Wire.Ready))) _readyPending = false;
        Send(Wire.Line(Wire.Menu, _hooks.Visible() ? Wire.Open : Wire.Closed));
    }

    /// <summary>Game notes shown as notifications per second; the rest are only logged (F3).</summary>
    internal const int MaxNotesPerSecond = 5;

    private long _notesSince; // pipe thread: start of the current second
    private int _notesShown, _notesHidden;

    // Pipe thread: a game that calls Note every frame mustn't bury the menu in toasts.
    private bool NoteShown()
    {
        var now = Environment.TickCount64;
        if (now - _notesSince >= 1000)
        {
            if (_notesHidden > 0)
                _hooks.Log.Warn($"Bridge \"{Name}\": the game sent more than {MaxNotesPerSecond} notes a second; {_notesHidden} were only logged, not shown.");
            (_notesSince, _notesShown, _notesHidden) = (now, 0, 0);
        }

        if (_notesShown < MaxNotesPerSecond)
        {
            _notesShown++;
            return true;
        }

        _notesHidden++;
        return false;
    }

    // A line for the game didn't fit in its queue (it stopped reading). Said once; the settings go out again once it reads.
    // A button press isn't sent again (it's an event, not a state), so the user is told too (F5).
    private void Overflowed()
    {
        if (Interlocked.Exchange(ref _resync, 1) == 0)
        {
            _hooks.Log.Warn($"Bridge \"{Name}\": the game stopped reading, so lines for it are being dropped (settings, button presses). " +
                "Every setting is sent again once it reads.");
            if (WarnOnce("overflow:notice"))
                _hooks.Post(() => Notifications.Show($"The game isn't reading the menu's bridge \"{Name}\": button presses are lost until it reads again.",
                    NoticeKind.Info));
        }

        ResyncIfIdle();
    }

    // The send thread may have emptied the queue (and called Drained) before the
    // resync flag was set: then nothing would ever call Drained again, so look now.
    private void ResyncIfIdle()
    {
        if (_server.Idle) _hooks.Post(Resync);
    }

    // Pipe send thread: the game's queue is empty again.
    internal void Drained()
    {
        if (Volatile.Read(ref _resync) != 0) _hooks.Post(Resync);
    }

    // Menu thread: after an overflow, every setting (and whether the menu is open) again, so the game's view is complete.
    // At most half a queue at a time, the rest after the game has read it: a resync
    // can never overflow the queue itself and start over forever.
    private void Resync()
    {
        if (!_connected || Interlocked.Exchange(ref _resync, 0) == 0) return;
        var batch = Math.Max(1, _server.QueueSize / 2);
        var skip = _resyncSent;
        var sent = 0;
        var more = false;
        foreach (var (name, value) in _hooks.Settings().Skip(skip))
        {
            if (sent == batch)
            {
                more = true;
                break;
            }

            SendSetting(name, value);
            sent++;
        }

        if (Volatile.Read(ref _resync) != 0)
        {
            _resyncSent = 0; // a line of this part was lost too: start over once the game has read
            ResyncIfIdle();
            return;
        }

        if (more)
        {
            _resyncSent = skip + sent;
            Interlocked.Exchange(ref _resync, 1); // the next part once the game has read this one
            ResyncIfIdle();
            return;
        }

        _resyncSent = 0;
        SendReady();
        var lost = Interlocked.Exchange(ref _lostPresses, 0);
        if (lost > 0) Notifications.Show($"Bridge caught up. Dropped button actions: {lost}.", NoticeKind.Error);
        _hooks.Log.Info($"Bridge \"{Name}\": the game reads again; {skip + sent} settings sent again" +
            (lost > 0 ? $", {lost} button press{(lost == 1 ? " was" : "es were")} lost." : "."));
    }
}
