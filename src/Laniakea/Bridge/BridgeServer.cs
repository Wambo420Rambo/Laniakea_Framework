using System.Globalization;
using System.IO.Pipes;
using System.Text;

namespace Laniakea.Bridge;

/// <summary>
/// The menu's end of the pipe: one game at a time, for the current Windows
/// user only. Reads on its own thread and writes on another; everything it
/// hears goes to <see cref="LaniakeaBridge"/>, which hands it to the menu thread.
/// </summary>
internal sealed partial class BridgeServer : IDisposable
{
    /// <summary>How long a client has to say its hello (a stalled one is dropped). The test seam.</summary>
    internal TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);

    // The connected program's real process id (0: unknown). A seam so the
    // refusal path can be tested where the OS can't tell (not Windows).
    internal Func<NamedPipeServerStream, int> ProcessOf = ClientProcess;

    /// <summary>How long the game may send nothing (a heartbeat keeps a healthy connection alive).</summary>
    internal TimeSpan ReadTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How many lines may wait for the game (the test seam).</summary>
    internal int QueueSize = 4096;

    // Connections that fail one after another before the bridge gives up (a broken pipe name, not a broken game).
    private const int MaxFailuresInARow = 5;

    private readonly string _pipe;
    private readonly LaniakeaBridge _bridge;
    private readonly CancellationTokenSource _stop = new();
    internal sealed class Session(int capacity, int version)
    {
        public readonly BufferedLines Outgoing = new(capacity);

        /// <summary>The protocol agreed with this game in the hello.</summary>
        public readonly int Version = version;
    }

    private volatile Session? _session;
    public bool IsCurrent(Session session) => ReferenceEquals(_session, session);
    internal enum SendResult { Unavailable, Queued, Full, TooLong, Skipped }
    private volatile NamedPipeServerStream? _current;

    /// <summary>How long <see cref="Dispose"/> waits for the bridge's threads to end.</summary>
    internal static readonly TimeSpan DisposeWait = TimeSpan.FromSeconds(2);

    private readonly Thread _thread;
    internal bool IsAlive => _thread.IsAlive;
    private int _disposed;

    public BridgeServer(string name, LaniakeaBridge bridge, string? pipePrefix = null)
    {
        _pipe = Wire.PipeName(name, pipePrefix);
        _bridge = bridge;
        _thread = new Thread(Run) { IsBackground = true, Name = "bridge server" };
        _thread.Start();
    }

    public bool Idle(Session session)
    {
        try { return IsCurrent(session) && session.Outgoing.Count == 0; }
        catch (ObjectDisposedException) { return false; }
    }

    // Always write to the captured peer's queue, never whichever peer has since arrived.
    public SendResult Send(Session session, string line, out int oversizedBytes)
    {
        oversizedBytes = 0;
        if (!IsCurrent(session)) return SendResult.Unavailable;
        if ((oversizedBytes = LineFramer.TooLong(line)) > 0) return SendResult.TooLong;
        try
        {
            if (session.Outgoing.TryAdd(line)) return SendResult.Queued;
            return IsCurrent(session) ? SendResult.Full : SendResult.Unavailable;
        }
        catch (InvalidOperationException)
        {
            return SendResult.Unavailable;
        }
    }

    /// <summary>
    /// Closes the pipe: the game sees the menu go (and turns its features off).
    /// Waits up to <see cref="DisposeWait"/> for the bridge's threads to end, so
    /// nothing is left running after the menu closes. Safe to call twice.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        _current?.Dispose(); // ends a blocked read
        if (Thread.CurrentThread != _thread) _thread.Join(DisposeWait);
        if (!_thread.IsAlive) _stop.Dispose(); // its wait handle, if a wait made one
    }

    // One game's connection: true if it said a matching hello.
    private bool Talk(NamedPipeServerStream server, long? deadline)
    {
        var reader = new LineReader(server);
        var writer = new StreamWriter(server, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        string? first;
        try
        {
            var timeout = deadline is { } due && _bridge.CloseWhenGameExits
                ? TimeSpan.FromMilliseconds(Math.Min(HandshakeTimeout.TotalMilliseconds, Remaining(due)))
                : HandshakeTimeout;
            first = reader.ReadLine(timeout, _stop.Token);
        }
        catch (InvalidDataException error)
        {
            _bridge.Failed($"A game connected to the bridge but its first line was broken ({error.Message}), so it was dropped.");
            return false;
        }

        if (deadline is { } expires && _bridge.CloseWhenGameExits && Remaining(expires) == 0)
            return false; // The listening loop issues the game-gone notification once.
        if (first is null)
        {
            _bridge.Failed("A game connected to the bridge but never said hello, so it was dropped. " +
                "Check that its plugin calls LaniakeaLink and keeps running.");
            return false;
        }

        var hello = Wire.Split(first);
        if (hello.At(0) != Wire.Hello || !Wire.TryVersion(hello.At(1), out var gameVersion))
        {
            const string problem = "The game plugin didn't start the bridge correctly. Restart the menu and game.";
            _bridge.Failed("Invalid game bridge hello.", problem);
            Refuse(server, Wire.Line(Wire.Error, problem));
            return false;
        }
        // A game from before negotiation sends no minimum: it speaks only its one version.
        var lowest = Wire.TryVersion(hello.At(3), out var gameMin) ? gameMin : gameVersion;
        var version = Wire.Negotiate(lowest, gameVersion);
        if (version < 0)
        {
            _bridge.OnVersionMismatch(gameVersion);
            Refuse(server, Wire.Line(Wire.Error, Wire.VersionMismatchMessage));
            return false;
        }

        // Checked before the send thread and its queue exist: a refused program
        // leaves nothing behind.
        _ = int.TryParse(hello.At(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var processId);
        var real = ProcessOf(server);
        if (real > 0 && processId > 0 && real != processId)
        {
            var problem = $"A program said it is process {processId} but is process {real}, so it was refused.";
            Refuse(server, Wire.Line(Wire.Error, problem));
            _bridge.Failed(problem);
            return false;
        }

        if (real > 0) processId = real; // the overlay follows the program that really connected
        var session = new Session(QueueSize, version);
        var outgoing = session.Outgoing;
        using var talking = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var token = talking.Token;
        var beat = version >= 4 ? BeatInterval : (TimeSpan?)null; // a protocol-3 game doesn't know beat
        var sender = new Thread(() => Pump(outgoing, writer, () => _bridge.Drained(session), token, beat)) { IsBackground = true, Name = "bridge server send" };
        sender.Start();
        _session = session;
        _bridge.OnConnected(session, processId);
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                if (reader.ReadLine(ReadTimeout, _stop.Token) is not { } line) break; // stalled: drop and listen again
                _bridge.Heard(session, Wire.Split(line));
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException)
        {
            // The game crashed or closed the pipe, or the menu is closing.
        }
        catch (InvalidDataException error)
        {
            // A line past LineFramer.MaxLineBytes: a broken client. Drop it; it may reconnect.
            server.Dispose();
            _bridge.Failed($"The game was disconnected: {error.Message}");
        }
        finally
        {
            _session = null;
            talking.Cancel();
            server.Dispose(); // A synchronous write can be blocked even after cancellation.
            if (sender.Join(1000)) outgoing.Dispose(); // a Send racing with this sees ObjectDisposed: the game left
            _bridge.OnDisconnected(session);
        }

        return true;
    }
}
