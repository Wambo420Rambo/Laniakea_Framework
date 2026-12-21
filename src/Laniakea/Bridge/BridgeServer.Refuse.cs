using System.IO.Pipes;
using System.Text;

namespace Laniakea.Bridge;

// Turning a client away without waiting on it.
internal sealed partial class BridgeServer
{
    /// <summary>How long a refused client has to take its error line. The test seam.</summary>
    internal TimeSpan RefuseTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Writes <paramref name="line"/> to a client that is being refused, waiting at most
    /// <see cref="RefuseTimeout"/>: the pipe has no buffer, so a client that never reads
    /// would otherwise hold the listening thread. The caller closes the pipe either way.
    /// </summary>
    private void Refuse(NamedPipeServerStream server, string line)
    {
        var bytes = new UTF8Encoding(false).GetBytes(line + "\n");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(RefuseTimeout);
        try
        {
            server.WriteAsync(bytes, timeout.Token).AsTask().Wait(timeout.Token);
        }
        catch (Exception error) when (error is OperationCanceledException or AggregateException or IOException or ObjectDisposedException)
        {
            // Not read in time, or already gone: the pipe is closed next anyway.
        }
    }
}