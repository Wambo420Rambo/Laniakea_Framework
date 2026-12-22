using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

// A full queue to the game: the resync after it, the handshake's ready, and the cap on game notes.
public sealed partial class LaniakeaBridge
{
    private int _resync; // 1 after a line for the game was lost: every setting goes out again once its queue drains
    private int _resyncCursor; // stable shared-row index for the next part
    private int _resyncSent; // settings actually queued across parts
    private bool _sendingResyncPart; // menu thread; a full queue is resumable inside this pass
    private bool _readyPending; // menu thread: "ready" of this connection hasn't gone out yet (its queue was full)
    private int _lostPresses; // button presses dropped with a full queue since the last resync (a press isn't state: it isn't sent again)

    private int _totalLost;
    private long _lastHeard;
    private long _waitingSince = Environment.TickCount64;
    internal int DroppedPresses => Volatile.Read(ref _totalLost);
    private volatile bool _incomplete;
    private bool _partialPending;
    internal bool SyncIncomplete => Connected && _incomplete;

    internal bool IsSyncing => Connected && Volatile.Read(ref _resync) != 0;
    internal string Status => !IsAlive ? "Bridge stopped" : !Connected ? "Waiting for game plugin" : IsSyncing ? "Syncing" : SyncIncomplete ? "Incomplete" : "Connected";

    internal long WaitingSeconds => Connected
        ? 0
        : Math.Max(0, Environment.TickCount64 - Interlocked.Read(ref _waitingSince)) / 1000;

    internal string? ConnectionHelp
    {
        get
        {
            if (!IsAlive) return "The bridge is no longer listening. Reopen the menu to retry.";
            if (!Connected)
            {
                var elapsed = $"Waiting: {WaitingSeconds}s.";
                return VersionMismatch
                    ? $"{elapsed} Last attempt rejected: the bridge protocol did not match. Install the plugin and menu from the same mod release."
                    : $"{elapsed} No compatible plugin is connected. If the game is already running, check its mod loader log for the plugin and confirm both sides use the same bridge name.";
            }
            if (SyncIncomplete) return "Some settings were skipped. Check types and size limits, then reconnect.";
            return IsSyncing
                ? "The game is catching up. Button actions may be dropped; check the game log if this persists."
                : null;
        }
    }

    // Explicit support export: fixed status and numeric counters, never transport names or raw logs.
    internal string DiagnosticSummary
    {
        get
        {
            var last = Interlocked.Read(ref _lastHeard);
            var age = !Connected || last == 0 ? "—" : $"{(Environment.TickCount64 - last) / 1000}s";
            var refusal = !Connected && LastRejectedProtocol is { } rejected
                ? $" · Last rejection: peer protocol {rejected}"
                : "";
            var state = !IsAlive ? "Stopped" : Connected ? (IsSyncing ? "Syncing" : SyncIncomplete ? "Incomplete" : "Connected") : $"Waiting ({WaitingSeconds}s)";
            return $"{state} · Local protocol {Wire.Protocol} · Last message {age} · Dropped actions {DroppedPresses}{refusal}";
        }
    }

    private void SendReady(BridgeServer.Session session)
    {
        if (_partialPending && Send(session, Wire.Partial) == BridgeServer.SendResult.Full) return;
        _partialPending = false;
        var becameReady = _readyPending && Volatile.Read(ref _resync) == 0 &&
            Send(session, Wire.Line(Wire.Ready)) == BridgeServer.SendResult.Queued;
        if (becameReady) _readyPending = false;
        Send(session, Wire.Line(Wire.Menu, _hooks.Visible() ? Wire.Open : Wire.Closed));

        if (becameReady && _server.IsCurrent(session))
        {
            _connectionAnnounced = true;
            NotifyConnection(GameConnected);
        }
    }

    /// <summary>Game notes shown as notifications per second; the rest are only logged.</summary>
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
    // A button press isn't sent again (it's an event, not a state), so the user is told too.
    private void Overflowed()
    {
        if (!_sendingResyncPart) (_resyncCursor, _resyncSent) = (0, 0); // a live update may belong to a prior part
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
        if (_session is { } session && _server.Idle(session)) _hooks.Post(() => Resync(session));
    }

    // Pipe send thread: the game's queue is empty again.
    internal void Drained(BridgeServer.Session session)
    {
        if (Volatile.Read(ref _resync) != 0 && _server.IsCurrent(session)) _hooks.Post(() => Resync(session));
    }

    // Menu thread: after an overflow, every setting (and whether the menu is open) again, so the game's view is complete.
    // Send at most half the line capacity per part, or less if we hit the byte
    // limit. A full buffer during this part resumes at the first unsent item.
    private void Resync(BridgeServer.Session session)
    {
        if (!ReferenceEquals(_session, session) || !_server.IsCurrent(session) ||
            Interlocked.Exchange(ref _resync, 0) == 0) return;
        var batch = Math.Max(1, _server.QueueSize / 2);
        var visited = 0;
        var more = false;
        _sendingResyncPart = true;
        try
        {
            foreach (var setting in _hooks.SettingsFrom(_resyncCursor))
            {
                if (visited == batch) { more = true; break; }
                if (setting.Failed) SettingSkipped(setting.Name);
                if (setting.Available)
                {
                    var result = SendSetting(setting.Name, setting.Value);
                    if (result == BridgeServer.SendResult.Unavailable) return;
                    if (result == BridgeServer.SendResult.Full) { more = true; break; }
                    if (result == BridgeServer.SendResult.Queued) _resyncSent++;
                }
                visited++;
            }
        }
        finally { _sendingResyncPart = false; }

        _resyncCursor += visited;
        if (more)
        {
            Interlocked.Exchange(ref _resync, 1); // the next part once the game has read this one
            ResyncIfIdle();
            return;
        }

        // Ready/visibility also need space. Keep the completed item's index so
        // a full last batch does not trigger a replay before the marker can fit.
        _sendingResyncPart = true;
        try { SendReady(session); }
        finally { _sendingResyncPart = false; }
        if (Volatile.Read(ref _resync) != 0)
        {
            ResyncIfIdle();
            return;
        }
        var sent = _resyncSent;
        (_resyncCursor, _resyncSent) = (0, 0);
        var lost = Interlocked.Exchange(ref _lostPresses, 0);
        if (lost > 0) Notifications.Show($"Bridge caught up. Dropped button actions: {lost}.", NoticeKind.Error);
        _hooks.Log.Info($"Bridge \"{Name}\": the game reads again; {sent} settings sent again" +
            (lost > 0 ? $", {lost} button press{(lost == 1 ? " was" : "es were")} lost." : "."));
    }
}
