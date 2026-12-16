using System.Collections.Concurrent;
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

    // Writes the queued lines; tells the bridge each time the queue runs empty (it re-sends after an overflow).
    private static void Pump(BlockingCollection<string> outgoing, StreamWriter writer, Action drained, CancellationToken token)
    {
        try
        {
            foreach (var line in outgoing.GetConsumingEnumerable(token))
            {
                writer.WriteLine(line);
                if (outgoing.Count == 0) drained();
            }
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Closing, or the game went away: the reader notices too.
        }
    }
}
