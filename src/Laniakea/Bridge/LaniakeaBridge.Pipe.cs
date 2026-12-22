using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

// What the pipe thread reports: a game connecting, leaving and talking, failures and a full queue.
public sealed partial class LaniakeaBridge
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _failures = new();
    private bool _connectionAnnounced; // menu thread: matches the up and down events
    private int _lastRejectedProtocol = -1;
    internal int? LastRejectedProtocol => Volatile.Read(ref _lastRejectedProtocol) is var value && value >= 0 ? value : null;
    internal bool VersionMismatch => LastRejectedProtocol.HasValue;

    internal void OnVersionMismatch(int gameVersion)
    {
        Volatile.Write(ref _lastRejectedProtocol, gameVersion);
        Failed(Wire.VersionMismatchMessage);
    }

    // Pipe thread → menu thread. Hello, then every setting, then ready (and whether the menu is open), so the game never sees a half-filled set.
    // A ready that didn't fit in the queue goes out after the resync's last part, so the game still turns on, with the full set.
    internal void OnConnected(BridgeServer.Session session, int processId)
    {
        Interlocked.Exchange(ref _lastHeard, 0);
        _hooks.Post(() => FinishConnect(session, processId));
    }

    private void FinishConnect(BridgeServer.Session session, int processId)
    {
        if (!_server.IsCurrent(session)) return;
        _partialPending = _incomplete = false;
        _session = session;
        Volatile.Write(ref _lastRejectedProtocol, -1);
        lock (_warningGate)
        {
            _warned.Clear();
            _warnedBytes = 0;
        }
        Interlocked.Exchange(ref _resync, 0);
        (_resyncCursor, _resyncSent) = (0, 0);
        _readyPending = true;
        _connectionAnnounced = false;
        Interlocked.Exchange(ref _lostPresses, 0);
        _failures.Clear();
        Interlocked.Exchange(ref _connectedAt, Environment.TickCount64);
        // Send available settings and any partial-sync warning before ready.
        Send(Wire.Line(Wire.Hello, session.Version.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var count = 0;
        foreach (var setting in _hooks.SettingsFrom(0))
        {
            if (setting.Failed) SettingSkipped(setting.Name);
            if (!setting.Available) continue;
            if (SendSetting(setting.Name, setting.Value) == BridgeServer.SendResult.Queued) count++;
        }

        if (!_server.IsCurrent(session)) return;
        _hooks.Log.Info($"Bridge \"{Name}\": game connected{(processId > 0 ? $" (process {processId})" : "")}, {count} settings to synchronize.");
        if (processId > 0) _hooks.Follow(processId);
        SendReady(session);
    }

    internal void OnDisconnected(BridgeServer.Session session)
    {
        Interlocked.Exchange(ref _waitingSince, Environment.TickCount64);
        _values.Clear();
        _publishedBytes = 0;
        _saidPublishLimit = false;
        ReleasePuts(session);
        _hooks.Post(() =>
        {
            if (!ReferenceEquals(_session, session)) return;
            _session = null;
            _hooks.Log.Info($"Bridge \"{Name}\": the game left.");
            if (_connectionAnnounced) NotifyConnection(GameDisconnected);
        });
    }

    private void NotifyConnection(Action? handlers)
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(); }
            catch (Exception error) { _hooks.Log.Error("Bridge connection handler failed", error); }
        }
    }

    // Pipe thread: the grace period ran out with no game back.
    internal bool GameGone()
    {
        if (!CloseWhenGameExits || !_hooks.Stop()) return false;
        _hooks.Log.Info($"Bridge \"{Name}\": the game didn't come back within {GracePeriod.TotalSeconds:0.#} s, so the menu closes (CloseWhenGameExits).");
        return true;
    }

    // A problem with the pipe or the game. A problem already reported since the
    // last good connection (a game that keeps reconnecting with the wrong
    // protocol, or switches between two problems) is not reported again.
    internal void Failed(string problem, string? userMessage = null)
    {
        if (_failures.Count > 64) _failures.Clear(); // texts with changing details must not pile up
        if (!_failures.TryAdd(problem, true)) return;
        _hooks.Log.Error(problem);
        _hooks.Post(() => Notifications.Show(userMessage ?? problem, NoticeKind.Error));
    }

    internal void Heard(BridgeServer.Session session, List<string> fields)
    {
        Interlocked.Exchange(ref _lastHeard, Environment.TickCount64);
        if (LogTraffic && fields.At(0) != Wire.Beat) _hooks.Log.Info($"Bridge \"{Name}\" ← {LineFramer.Preview(string.Join(" ", fields), 1024)}");
        switch (fields.At(0))
        {
            case Wire.Publish:
                ReceivePublished(fields.At(1), fields.At(2));
                break;
            case Wire.Note:
                var kind = Enum.TryParse<NoticeKind>(fields.At(1), true, out var parsed) && Enum.IsDefined(parsed)
                    ? parsed : NoticeKind.Info;
                var text = LineFramer.Preview(fields.At(2), 1024);
                _hooks.Log.Write(kind == NoticeKind.Error ? LogLevel.Error : LogLevel.Info, $"Bridge \"{Name}\": game note: {text}");
                if (NoteShown()) PostNote(session, text, kind);
                break;
            case Wire.Put:
                Put(session, fields.At(1), fields.At(2));
                break;
            case Wire.Partial:
                if (ReferenceEquals(_session, session)) _incomplete = true;
                break;
            case Wire.Beat:
                break;
            default:
                var unknown = LineFramer.Preview(fields.At(0));
                if (WarnOnce("line:" + unknown))
                    _hooks.Log.Warn($"Bridge \"{Name}\": the game sent \"{unknown}\", which this menu doesn't know. Is one side's bridge older?");
                break;
        }
    }

    // Only the active pipe reader mutates this cache. Value<T> reads concurrently.
    private void ReceivePublished(string name, string value)
    {
        if (!LineFramer.ValidName(name)) return;
        var known = _values.TryGetValue(name, out var previous);
        var bytes = LineFramer.RetainedBytes(value) + (known
            ? -LineFramer.RetainedBytes(previous!) : LineFramer.RetainedBytes(name));
        if ((!known && _values.Count >= MaxTracked) || _publishedBytes + bytes > PublishedByteLimit)
        {
            if (!_saidPublishLimit)
            {
                _saidPublishLimit = true;
                _hooks.Log.Warn($"Bridge \"{Name}\": its published values exceeded the name or memory limit; extra data is ignored.");
            }
            return;
        }
        _values[name] = value;
        _publishedBytes += bytes;
        if (!known) _hooks.Log.Info($"Bridge \"{Name}\": the game publishes \"{name}\".");
    }

    private int _postedNotes;

    private void PostNote(BridgeServer.Session session, string text, NoticeKind kind)
    {
        if (Interlocked.Increment(ref _postedNotes) > 32)
        {
            Interlocked.Decrement(ref _postedNotes);
            return;
        }
        _hooks.Post(() =>
        {
            try { if (_server.IsCurrent(session)) Notifications.Show(text, kind); }
            finally { Interlocked.Decrement(ref _postedNotes); }
        });
    }

    // One "set" line. A value longer than the game accepts (LineFramer.MaxLineBytes)
    // would make the game drop the connection, reconnect and get it again,
    // forever: it isn't sent, and that is said once per setting.
    private BridgeServer.SendResult SendSetting(string name, object? value)
    {
        if (_session is not { } session) return BridgeServer.SendResult.Unavailable;
        string line;
        bool fits;
        int bytes;
        try { fits = Wire.TryBoundedLine(Wire.Set, name, Text(value), out line, out bytes); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            SettingSkipped(name);
            return BridgeServer.SendResult.Skipped;
        }
        var result = fits ? Send(session, line, out bytes) : BridgeServer.SendResult.TooLong;
        if (result == BridgeServer.SendResult.TooLong) MarkIncomplete();
        if (result == BridgeServer.SendResult.TooLong && WarnOnce("too-long:" + name))
            _hooks.Log.Warn($"Bridge \"{Name}\": the setting \"{name}\" is at least {bytes / 1024} KB as text, more than the bridge's " +
                $"{LineFramer.MaxLineBytes / 1024} KB line limit, so the game doesn't get it (it keeps the last value it had, or its fallback).");
        return result;
    }
}
