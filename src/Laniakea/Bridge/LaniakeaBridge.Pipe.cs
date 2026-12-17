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
    // A ready that didn't fit in the queue goes out after the resync's last part, so the game still turns on, with the full set (F2).
    internal void OnConnected(BridgeServer.Session session, int processId) => _hooks.Post(() =>
    {
        if (!_server.IsCurrent(session)) return;
        _session = session;
        Volatile.Write(ref _lastRejectedProtocol, -1);
        _warned.Clear();
        Interlocked.Exchange(ref _resync, 0);
        _resyncSent = 0;
        _readyPending = true;
        _connectionAnnounced = false;
        Interlocked.Exchange(ref _lostPresses, 0);
        _failures.Clear();
        Interlocked.Exchange(ref _connectedAt, Environment.TickCount64);
        // Hello, then every setting, then ready: the game's features turn on with a complete set.
        Send(Wire.Line(Wire.Hello, Wire.Protocol.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var count = 0;
        foreach (var (name, value) in _hooks.Settings())
        {
            SendSetting(name, value);
            count++;
        }

        if (!_server.IsCurrent(session)) return;
        _hooks.Log.Info($"Bridge \"{Name}\": game connected{(processId > 0 ? $" (process {processId})" : "")}, {count} settings to synchronize.");
        if (processId > 0) _hooks.Follow(processId);
        SendReady(session);
    });

    internal void OnDisconnected(BridgeServer.Session session)
    {
        _values.Clear();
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
    // protocol, or switches between two problems) is not reported again (N5).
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
        if (LogTraffic && fields.At(0) != Wire.Beat) _hooks.Log.Info($"Bridge \"{Name}\" ← {string.Join(" ", fields)}");
        switch (fields.At(0))
        {
            case Wire.Publish:
                var published = fields.At(1);
                if (!_values.ContainsKey(published) && _values.Count >= MaxTracked)
                {
                    // A game that publishes without end must not grow the menu's memory forever.
                    if (WarnOnce("cap:values"))
                        _hooks.Log.Warn($"Bridge \"{Name}\": over {MaxTracked} published names; new ones are ignored.");
                    break;
                }
                if (_values.TryAdd(published, fields.At(2)))
                    _hooks.Log.Info($"Bridge \"{Name}\": the game publishes \"{published}\".");
                else
                    _values[published] = fields.At(2);
                break;
            case Wire.Note:
                var kind = Enum.TryParse<NoticeKind>(fields.At(1), true, out var parsed) ? parsed : NoticeKind.Info;
                var text = fields.At(2);
                _hooks.Log.Write(kind == NoticeKind.Error ? LogLevel.Error : LogLevel.Info, $"Bridge \"{Name}\": game note: {text}");
                if (NoteShown()) _hooks.Post(() =>
                {
                    if (_server.IsCurrent(session)) Notifications.Show(text, kind);
                });
                break;
            case Wire.Put:
                Put(session, fields.At(1), fields.At(2));
                break;
            case Wire.Beat:
                break;
            default:
                if (WarnOnce("line:" + fields.At(0)))
                    _hooks.Log.Warn($"Bridge \"{Name}\": the game sent \"{fields.At(0)}\", which this menu doesn't know. Is one side's bridge older?");
                break;
        }
    }

    // One "set" line. A value longer than the game accepts (LineFramer.MaxLineBytes)
    // would make the game drop the connection, reconnect and get it again,
    // forever: it isn't sent, and that is said once per setting.
    private void SendSetting(string name, object? value)
    {
        var line = Wire.Line(Wire.Set, name, Text(value));
        var bytes = LineFramer.TooLong(line);
        if (bytes == 0)
        {
            Send(line);
            return;
        }

        if (WarnOnce("too-long:" + name))
            _hooks.Log.Warn($"Bridge \"{Name}\": the setting \"{name}\" is {bytes / 1024} KB as text, more than the bridge's " +
                $"{LineFramer.MaxLineBytes / 1024} KB line limit, so the game doesn't get it (it keeps the last value it had, or its fallback).");
    }
}
