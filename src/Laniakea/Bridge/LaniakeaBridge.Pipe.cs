using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

// What the pipe thread reports: a game connecting, leaving and talking, failures and a full queue.
public sealed partial class LaniakeaBridge
{
    private int _resync; // 1 after a line for the game was lost: every setting goes out again once its queue drains
    private int _resyncSent; // settings of the current resync already sent (it goes out in parts, N4)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _failures = new();

    // Pipe thread → menu thread. Hello, then every setting, then ready (and whether the menu is open), so the game never sees a half-filled set.
    internal void OnConnected(int processId, int protocol = Wire.Protocol) => _hooks.Post(() =>
    {
        _connected = true;
        _protocol = protocol;
        _warned.Clear();
        Interlocked.Exchange(ref _resync, 0);
        _resyncSent = 0;
        _failures.Clear();
        Interlocked.Exchange(ref _connectedAt, Environment.TickCount64);
        // Hello, then every setting, then ready: the game's features turn on with a complete set.
        Send(Wire.Line(Wire.Hello, protocol.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var count = 0;
        foreach (var (name, value) in _hooks.Settings())
        {
            SendSetting(name, value);
            count++;
        }

        Send(Wire.Line(Wire.Ready));
        Send(Wire.Line(Wire.Menu, _hooks.Visible() ? Wire.Open : Wire.Closed));
        _hooks.Log.Info($"Bridge \"{Name}\": game connected{(processId > 0 ? $" (process {processId})" : "")}, {count} settings sent.");
        if (processId > 0) _hooks.Follow(processId);
        GameConnected?.Invoke();
    });

    internal void OnDisconnected()
    {
        _values.Clear();
        _hooks.Post(() =>
        {
            if (!_connected) return;
            _connected = false;
            _hooks.Log.Info($"Bridge \"{Name}\": the game left.");
            GameDisconnected?.Invoke();
        });
    }

    // Pipe thread: the grace period ran out with no game back.
    internal void GameGone()
    {
        if (!CloseWhenGameExits) return;
        _hooks.Log.Info($"Bridge \"{Name}\": the game didn't come back within {GracePeriod.TotalSeconds:0.#} s, so the menu closes (CloseWhenGameExits).");
        _hooks.Stop();
    }

    // A problem with the pipe or the game. A problem already reported since the
    // last good connection (a game that keeps reconnecting with the wrong
    // protocol, or switches between two problems) is not reported again (N5).
    internal void Failed(string problem)
    {
        if (_failures.Count > 64) _failures.Clear(); // texts with changing details must not pile up
        if (!_failures.TryAdd(problem, true)) return;
        _hooks.Log.Error(problem);
        _hooks.Post(() => Notifications.Show(problem, NoticeKind.Error));
    }

    internal void Heard(List<string> fields)
    {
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
                _hooks.Post(() => Notifications.Show(text, kind));
                break;
            case Wire.Put:
                Put(fields.At(1), fields.At(2));
                break;
            case Wire.Beat:
                break;
            default:
                if (WarnOnce("line:" + fields.At(0)))
                    _hooks.Log.Warn($"Bridge \"{Name}\": the game sent \"{fields.At(0)}\", which this menu doesn't know. Is one side's bridge older?");
                break;
        }
    }

    // A line for the game didn't fit in its queue (it stopped reading). Said once; the settings go out again once it reads.
    private void Overflowed()
    {
        if (Interlocked.Exchange(ref _resync, 1) == 0)
            _hooks.Log.Warn($"Bridge \"{Name}\": the game stopped reading, so lines for it are being dropped (settings, button presses). " +
                "Every setting is sent again once it reads.");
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
        Send(Wire.Line(Wire.Menu, _hooks.Visible() ? Wire.Open : Wire.Closed));
        _hooks.Log.Info($"Bridge \"{Name}\": the game reads again; {skip + sent} settings sent again.");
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
