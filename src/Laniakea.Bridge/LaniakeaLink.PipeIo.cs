using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Laniakea.Bridge;

// The two ends of a connection's traffic: one read that honours cancellation, and the send thread.
public sealed partial class LaniakeaLink
{
    /// <summary>
    /// One read that ends when <paramref name="token"/> is cancelled, on every runtime. On .NET
    /// Framework (and Mono) a pipe's ReadAsync checks the token only before it starts, so a menu
    /// that went silent would block it forever and no timeout would fire. Here the wait is
    /// cancelled instead, and the pipe is closed, which ends the pending read there too.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="token"/> was cancelled.</exception>
    private static int Read(Stream pipe, byte[] buffer, CancellationToken token)
    {
        var read = pipe.ReadAsync(buffer, 0, buffer.Length, token);
        try
        {
            read.Wait(token);
        }
        catch (OperationCanceledException)
        {
            pipe.Dispose(); // the read can't outlive the connection; Talk drops it next
            _ = read.ContinueWith(static done => _ = done.Exception, TaskContinuationOptions.OnlyOnFaulted); // observed, not thrown later
            throw;
        }
        catch (AggregateException error) when (error.InnerException is { } inner)
        {
            // The read itself failed or was cancelled: its own exception, as an awaited read throws it.
            ExceptionDispatchInfo.Capture(inner).Throw();
            throw;
        }

        return read.Result;
    }

    private void Send(StreamWriter writer, Session session, CancellationToken token)
    {
        try
        {
            // Waits at most one heartbeat for outgoing lines; when nothing was sent for
            // that long, says "beat" itself. Independent of Poll: a paused game loop
            // (loading screen, minimized) must not look like a stalled client.
            var lastBeat = Environment.TickCount;
            while (!token.IsCancellationRequested)
            {
                var interval = (int)Heartbeat.TotalMilliseconds; // clamped to 50 ms..5 s
                if (session.Outgoing.TryTake(out var line, interval, token))
                {
                    writer.WriteLine(line);
                    Traffic("→", line);
                    lastBeat = Environment.TickCount;
                }
                else if (ReferenceEquals(_readySession, session) && Environment.TickCount - lastBeat >= interval)
                {
                    writer.WriteLine(Wire.Line(Wire.Beat));
                    lastBeat = Environment.TickCount;
                }
            }
        }
        catch (Exception)
        {
            // Cancelled, or the pipe broke: the reader notices too.
        }
        finally
        {
            // Talk waits only so long for this thread; a write that blocked longer releases the queue here.
            if (token.IsCancellationRequested) session.Outgoing.Dispose();
        }
    }
}
