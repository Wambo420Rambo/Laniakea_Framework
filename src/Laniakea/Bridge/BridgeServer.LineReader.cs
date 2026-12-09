using System.IO.Pipes;
using System.Runtime.ExceptionServices;

namespace Laniakea.Bridge;

// One connection's lines, with a deadline so a silent client is dropped.
internal sealed partial class BridgeServer
{
    private sealed class LineReader(NamedPipeServerStream stream)
    {
        private readonly byte[] _buffer = new byte[4096];
        private readonly LineFramer _lines = new();

        /// <summary>The next line, or null when the client went, stayed silent past <paramref name="timeout"/>, or the menu closes.</summary>
        /// <exception cref="InvalidDataException">The client sent a line longer than <see cref="LineFramer.MaxLineBytes"/>.</exception>
        public string? ReadLine(TimeSpan timeout, CancellationToken stop)
        {
            var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
            while (true)
            {
                if (_lines.TryTake(out var line)) return line;

                var remaining = deadline - Environment.TickCount64;
                if (remaining <= 0)
                {
                    stream.Dispose(); // ends the pending read and frees this pipe instance for the next client
                    return null;
                }

                var read = stream.ReadAsync(_buffer.AsMemory(), stop).AsTask();
                try
                {
                    if (!read.Wait((int)Math.Min(remaining, int.MaxValue), stop))
                    {
                        stream.Dispose();
                        return null;
                    }
                }
                catch (AggregateException error) when (error.InnerException is OperationCanceledException)
                {
                    return null;
                }
                catch (AggregateException error) when (error.InnerException is { } inner)
                {
                    // A faulted read (the pipe broke or was closed): the real error, so the
                    // caller's IOException/ObjectDisposedException handling sees it.
                    ExceptionDispatchInfo.Throw(inner);
                }

                if (read.Result == 0) return null;
                _lines.Append(_buffer, read.Result);
            }
        }
    }
}
