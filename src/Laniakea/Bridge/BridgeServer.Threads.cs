using System.IO.Pipes;

namespace Laniakea.Bridge;

// Waiting for a game, and the thread that writes to it.
internal sealed partial class BridgeServer
{
    // Waits for a game. A game that just left gets a grace period to come back (a restart) before the menu is told it's gone.
    private bool WaitForGame(NamedPipeServerStream server, ref long? deadline)
    {
        var waiting = server.WaitForConnectionAsync(_stop.Token);
        if (deadline is { } expires)
        {
            // Task timeouts and TickCount64 have different resolutions. A timed-out
            // wait can return before the tick clock reaches the deadline.
            while (Remaining(expires) is > 0 and var remaining)
                if (Wait(waiting, TimeSpan.FromMilliseconds(remaining))) break;
            if (CheckGrace(ref deadline)) return false;
        }
        Wait(waiting, Timeout.InfiniteTimeSpan);
        return !_stop.IsCancellationRequested;
    }

    private static long Remaining(long deadline) => Math.Max(0, deadline - Environment.TickCount64);

    private bool CheckGrace(ref long? deadline)
    {
        if (deadline is not { } expires || Remaining(expires) != 0) return false;
        deadline = null;
        return _bridge.GameGone();
    }

    private bool Wait(Task task, TimeSpan timeout)
    {
        try
        {
            return task.Wait(timeout, _stop.Token);
        }
        catch (AggregateException error) when (error.InnerException is OperationCanceledException)
        {
            throw error.InnerException;
        }
    }

    /// <summary>
    /// How long the menu stays silent before it sends "beat" to a game of protocol 4 or newer,
    /// which drops a menu it hasn't heard from for 15 seconds. The test seam.
    /// </summary>
    internal TimeSpan BeatInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Writes the queued lines; tells the bridge each time the queue runs empty (it re-sends after an overflow).
    /// With <paramref name="beat"/>, an idle connection gets a "beat" line that often. It doesn't wait
    /// for the menu thread: a menu that draws no frames for a while (device recovery, an attached host
    /// that is minimized) is still the menu, and the game keeps its settings instead of falling back
    /// to the defaults. The game does the same for its own paused loop.
    /// </summary>
    internal static void Pump(BufferedLines outgoing, StreamWriter writer, Action drained, CancellationToken token, TimeSpan? beat)
    {
        var wait = beat is { } interval ? (int)Math.Clamp(interval.TotalMilliseconds, 1, int.MaxValue) : Timeout.Infinite;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (outgoing.TryTake(out var line, wait, token))
                {
                    writer.WriteLine(line);
                    if (outgoing.Count == 0) drained();
                }
                else if (beat is not null && !token.IsCancellationRequested)
                {
                    writer.WriteLine(Wire.Beat);
                }
            }
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Closing, or the game went away: the reader notices too.
        }
        finally
        {
            // Talk waits only a second for this thread. A write that blocked longer ends here
            // (the pipe was closed), so the queue is released now; only once the connection is
            // over, never while a producer could still mistake it for a slow game.
            if (token.IsCancellationRequested) outgoing.Dispose();
        }
    }
}
