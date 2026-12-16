using System.Collections.Concurrent;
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
    private volatile BlockingCollection<string>? _outgoing;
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

    /// <summary>
    /// Queues a line for the game; dropped while none is connected. False when
    /// a game is connected but its queue is full (it stopped reading): the
    /// line is lost and <see cref="LaniakeaBridge"/> re-sends every setting once
    /// the queue has drained.
    /// </summary>
    /// <summary>True while a game is connected and every queued line has gone to the pipe.</summary>
    public bool Idle => _outgoing is { Count: 0 };

    public bool Send(string line)
    {
        try
        {
            return _outgoing?.TryAdd(line) ?? true;
        }
        catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException)
        {
            return true; // The game left this instant.
        }
    }

    /// <summary>
    /// Closes the pipe: the game sees the menu go (and turns its features off).
    /// Waits up to <see cref="DisposeWait"/> for the bridge's threads to end, so
    /// nothing is left running after the menu closes (F6). Safe to call twice.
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
    private bool Talk(NamedPipeServerStream server)
    {
        var reader = new LineReader(server);
        var writer = new StreamWriter(server, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        string? first;
        try
        {
            first = reader.ReadLine(HandshakeTimeout, _stop.Token);
        }
        catch (InvalidDataException error)
        {
            _bridge.Failed($"A game connected to the bridge but its first line was broken ({error.Message}), so it was dropped.");
            return false;
        }

        if (first is null)
        {
            _bridge.Failed("A game connected to the bridge but never said hello, so it was dropped. " +
                "Check that its plugin calls LaniakeaLink and keeps running.");
            return false;
        }

        var hello = Wire.Split(first);
        var agreed = hello.At(0) == Wire.Hello ? Wire.Agreed(hello.At(1)) : 0;
        if (agreed == 0)
        {
            var problem = $"The game's bridge speaks protocol {(hello.At(1) is { Length: > 0 } v ? v : "?")}, this menu {Wire.OldestProtocol} to {Wire.Protocol}: update the older one.";
            writer.WriteLine(Wire.Line(Wire.Error, problem));
            _bridge.Failed(problem);
            return false;
        }

        // Checked before the send thread and its queue exist: a refused program
        // leaves nothing behind.
        _ = int.TryParse(hello.At(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var processId);
        var real = ProcessOf(server);
        if (real > 0 && processId > 0 && real != processId)
        {
            var problem = $"A program said it is process {processId} but is process {real}, so it was refused.";
            writer.WriteLine(Wire.Line(Wire.Error, problem));
            _bridge.Failed(problem);
            return false;
        }

        if (real > 0) processId = real; // the overlay follows the program that really connected
        var outgoing = new BlockingCollection<string>(QueueSize);
        using var talking = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var sender = new Thread(() => Pump(outgoing, writer, _bridge.Drained, talking.Token)) { IsBackground = true, Name = "bridge server send" };
        sender.Start();
        _outgoing = outgoing;
        _bridge.OnConnected(processId, agreed);
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                if (reader.ReadLine(ReadTimeout, _stop.Token) is not { } line) break; // stalled: drop and listen again
                _bridge.Heard(Wire.Split(line));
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
            _outgoing = null;
            outgoing.CompleteAdding();
            talking.Cancel();
            if (sender.Join(1000)) outgoing.Dispose(); // a Send racing with this sees ObjectDisposed: the game left
            _bridge.OnDisconnected();
        }

        return true;
    }
}
