using System.Collections.Concurrent;
using Laniakea.Bridge;
using Laniakea.Host;

namespace Laniakea;

/// <summary>
/// The menu's side of a game mod link, from <see cref="LaniakeaApp{TSettings}.OpenBridge"/>.
/// A mod in the game (any loader) connects with the <c>Laniakea.Bridge</c>
/// package: <c>LaniakeaLink.Connect("Bloodshed")</c>. The bridge then sends it
/// every setting, and each change after; tells it when a <c>[Button]</c> is
/// pressed and when the menu opens or closes; and receives the values it
/// publishes (<see cref="Value{T}"/>) and its notes (shown as notifications).
/// <para>Threads: the pipe is read on a background thread. Notes and the
/// <see cref="GameConnected"/> / <see cref="GameDisconnected"/> events are
/// handed to the menu thread; <see cref="Value{T}"/> works from any thread.</para>
/// <para>Only programs of the same Windows user can connect.</para>
/// <para>What happens is written to the app's <c>menu.Log</c>: the game
/// connecting and leaving, its notes, the names it publishes, and a
/// <see cref="Value(string)"/> for a name the game never published (with the
/// closest name, for typos). To see every line on the pipe, turn on
/// <see cref="LogTraffic"/> (or the game side's <c>link.LogTraffic</c>).</para>
/// </summary>
public sealed partial class LaniakeaBridge : IDisposable
{
    /// <summary>Cap on the distinct names the menu tracks from one game, mirroring the game side's <c>MaxQueuedCallbacks</c>.</summary>
    internal const int MaxTracked = 10_000;

    // Warn (or track) once per key, but never past the cap: a game sending endless distinct names can't grow memory forever.
    private bool WarnOnce(string key) => _warned.Count < MaxTracked && _warned.TryAdd(key, true);

    private readonly ConcurrentDictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _warned = new(StringComparer.Ordinal);
    private long _connectedAt;
    private readonly BridgeServer _server;
    private readonly BridgeHooks _hooks;
    private volatile BridgeServer.Session? _session;

    internal LaniakeaBridge(string name, BridgeHooks hooks, string? pipePrefix = null)
    {
        Name = name;
        _hooks = hooks;
        _server = new BridgeServer(name, this, pipePrefix);
    }

    /// <summary>The name the game connects with.</summary>
    public string Name { get; }

    /// <summary>True while a game is connected (from its hello until it leaves).</summary>
    public bool Connected => _session is { } session && _server.IsCurrent(session);

    internal string[] SharedSettings { get; init; } = [];

    /// <summary>
    /// True (the default): when the game leaves (it quit or crashed) and
    /// doesn't come back within <see cref="GracePeriod"/>, the menu closes.
    /// A restart inside the grace period reconnects and keeps the menu.
    /// False: the menu stays open between game sessions.
    /// </summary>
    public bool CloseWhenGameExits { get; set; } = true;

    /// <summary>How long a game that left may take to reconnect before the menu closes. 3 seconds by default.</summary>
    public TimeSpan GracePeriod { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// When true, <c>menu.Log</c> also gets every line sent ("→") and received
    /// ("←") on the pipe, heartbeats left out, at INFO. Off by default: turn it
    /// on while debugging, it writes a line for every change.
    /// <code>#if DEBUG
    /// bridge.LogTraffic = true;
    /// #endif</code>
    /// </summary>
    public bool LogTraffic { get; set; }

    /// <summary>
    /// Raised on the menu thread once the initial settings and the ready marker
    /// are queued in order. This does not acknowledge receipt by the game.
    /// </summary>
    public event Action? GameConnected;

    /// <summary>Raised on the menu thread when a game that completed menu-side startup leaves.</summary>
    public event Action? GameDisconnected;

    /// <summary>How long the game has to say its hello when it connects (the test seam).</summary>
    /// <summary>The test seam for the connected program's real process id.</summary>
    internal Func<System.IO.Pipes.NamedPipeServerStream, int> ProcessOf
    {
        get => _server.ProcessOf;
        set => _server.ProcessOf = value;
    }

    internal TimeSpan HandshakeTimeout
    {
        get => _server.HandshakeTimeout;
        set => _server.HandshakeTimeout = value;
    }

    /// <summary>How many lines may wait for the game before they are dropped (the test seam; set before a game connects).</summary>
    internal int QueueSize
    {
        get => _server.QueueSize;
        set => _server.QueueSize = value;
    }

    /// <summary>How long the connected game may be silent before it is dropped.</summary>
    internal TimeSpan ReadTimeout
    {
        get => _server.ReadTimeout;
        set => _server.ReadTimeout = value;
    }

    /// <summary>
    /// A value the game published, as text, or null (none yet, or no game
    /// connected). A name the game still hasn't published 3 seconds after it
    /// connected is reported once to <c>menu.Log</c>.
    /// </summary>
    public string? Value(string name)
    {
        if (_values.TryGetValue(name, out var value)) return value;
        if (Connected && Environment.TickCount64 - Interlocked.Read(ref _connectedAt) >= 3000 && WarnOnce("value:" + name))
            _hooks.Log.Warn($"Bridge \"{Name}\": Value(\"{name}\"): the game hasn't published a value with that name.{Names.Hint(name, _values.Keys)}");
        return null;
    }

    /// <summary>
    /// A value the game published, converted (bool, numbers, enums, strings),
    /// or <paramref name="fallback"/>. For a label row:
    /// <code>[Label] public string Enemies => $"{_app?.Bridge?.Value("Enemies", 0)} enemies";</code>
    /// </summary>
    public T Value<T>(string name, T fallback = default!) =>
        Value(name) is { } text && BridgeText.TryParse(text, out T value) ? value : fallback;

    /// <summary>Closes the pipe; the game's <c>MenuLost</c> fires. Done for you when the menu closes.</summary>
    public void Dispose() => _server.Dispose();

    internal bool IsAlive => _server.IsAlive;

    // Every line to the game goes through here, so LogTraffic sees it.
    private bool Send(string line)
    {
        return _session is { } session && Send(session, line) == BridgeServer.SendResult.Queued;
    }

    private BridgeServer.SendResult Send(BridgeServer.Session session, string line)
    {
        var result = _server.Send(session, line);
        if (result == BridgeServer.SendResult.Queued)
        {
            Traffic("→", line);
        }
        else if (result == BridgeServer.SendResult.Full) Overflowed();
        return result;
    }

    private void Traffic(string arrow, string line)
    {
        if (LogTraffic && line != Wire.Beat) _hooks.Log.Info($"Bridge \"{Name}\" {arrow} {string.Join(" ", Wire.Split(line))}");
    }

    // Menu thread: a setting changed, a button was pressed, the menu opened or closed.
    internal void SettingChanged(string name, object? value)
    {
        if (Connected) SendSetting(name, value);
    }

    // A keybind goes as "Key:Mode", a list as JSON, the rest as Values formats them.
    internal static string Text(object? value) => value switch
    {
        Bind bind => bind.Key + ":" + bind.Mode,
        _ => BridgeText.Format(value),
    };

    internal bool Pressed(string name)
    {
        if (_session is not { } session || !_server.IsCurrent(session)) return false;
        if (_readyPending)
        {
            Interlocked.Increment(ref _lostPresses);
            Interlocked.Increment(ref _totalLost);
            if (WarnOnce("startup:press"))
                _hooks.Log.Warn($"Bridge \"{Name}\": an action was dropped while the game was still synchronizing settings.");
            return true; // Remote action: do not fall back to running the local button method.
        }

        switch (Send(session, Wire.Line(Wire.Press, name)))
        {
            case BridgeServer.SendResult.Full:
                Interlocked.Increment(ref _lostPresses);
                Interlocked.Increment(ref _totalLost);
                break;
            case BridgeServer.SendResult.Unavailable:
                Interlocked.Increment(ref _totalLost);
                _hooks.Log.Warn($"Bridge \"{Name}\": the game disconnected before button action \"{name}\" could be sent.");
                _hooks.Post(() => Notifications.Show("The game disconnected before the action could be sent.", NoticeKind.Info));
                break;
        }
        return true;
    }

    internal void MenuToggled(bool open)
    {
        if (Connected) Send(Wire.Line(Wire.Menu, open ? Wire.Open : Wire.Closed));
    }
}
