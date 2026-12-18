using System.IO.Pipes;

namespace Laniakea.Bridge;

// The listening loop: one pipe instance per game, again and again until the menu closes.
internal sealed partial class BridgeServer
{
    private void Run()
    {
        long? restartDeadline = null;
        var failures = 0;
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream server;
            try
            {
                server = CreatePipe();
            }
            catch (Exception error) when (_stop.IsCancellationRequested || error is OperationCanceledException)
            {
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Most likely another menu (or another program) already has a pipe with this name.
                _bridge.Failed($"The bridge \"{_pipe}\" couldn't open: {error.Message}", "Could not start the game connection.");
                return;
            }
            catch (Exception error)
            {
                // Anything else (e.g. the name is held by an elevated process: access denied).
                // A bridge thread must never take the menu down: report it and stop the bridge.
                _bridge.Failed($"The bridge \"{_pipe}\" stopped: {error.GetType().Name}: {error.Message}", "The game connection stopped.");
                return;
            }

            using (server)
            {
                try
                {
                    _current = server;
                    if (!WaitForGame(server, ref restartDeadline)) return;
                    if (Talk(server, restartDeadline))
                    {
                        failures = 0;
                        restartDeadline = Environment.TickCount64 + (long)Math.Clamp(_bridge.GracePeriod.TotalMilliseconds, 0, int.MaxValue);
                    }
                    else if (CheckGrace(ref restartDeadline)) return;
                }
                catch (Exception error) when (_stop.IsCancellationRequested || error is OperationCanceledException)
                {
                    return;
                }
                catch (Exception error)
                {
                    // One connection broke in a way the read loop didn't expect. Drop it and
                    // listen again, so the next game can connect without a menu restart; only
                    // the same failure over and over stops the bridge.
                    if (++failures >= MaxFailuresInARow)
                    {
                        _bridge.Failed($"The bridge \"{_pipe}\" stopped: {error.GetType().Name}: {error.Message}", "The game connection stopped.");
                        return;
                    }

                    _bridge.Failed($"The game was disconnected: {error.GetType().Name}: {error.Message}", "The game disconnected. Waiting to reconnect.");
                }
            }
        }
    }
}
