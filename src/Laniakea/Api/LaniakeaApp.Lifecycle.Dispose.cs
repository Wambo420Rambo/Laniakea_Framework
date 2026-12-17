namespace Laniakea;

// Dispose can race a fallible start. Only wait for Closed after a start
// succeeds, or take ownership of closing an app that has rolled back.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Stops the menu and waits for it to close and save. On the menu's own
    /// thread this requests shutdown without waiting. Before startup, disposal
    /// closes the app without starting it or saving settings.
    /// With <see cref="Attach"/>, dispose on the host render thread after submitting
    /// or discarding outstanding draw data, before destroying the renderer. If
    /// called from inside Draw, finish the frame with <see cref="LaniakeaFrame.CompleteFrame"/>
    /// to complete a deferred close. From another thread, use <see cref="Stop"/>
    /// and keep the host drawing until <see cref="Closed"/> completes.
    /// </summary>
    /// <exception cref="InvalidOperationException">An attached menu is still running
    /// and disposal was requested from outside its host render thread.</exception>
    public void Dispose()
    {
        while (true)
        {
            lock (_bridgeGate)
            {
                if (_life.TryCloseBeforeStart())
                {
                    _closing = true;
                    try { _bridge?.Dispose(); }
                    finally
                    {
                        _bridge = null;
                        Setup.Context.Bridge = null;
                        Setup.Context.Sound.Close();
                        Setup.Context.ReleaseCurrent();
                        _life.Close();
                    }
                    return;
                }
            }

            var (created, running, attached, starting) = _life.ObserveStart();
            if (created) continue; // the observed start rolled back; try closing it as unstarted
            if (!running) return;
            var onMenuThread = Thread.CurrentThread == _life.Thread;
            var backend = _backend;
            if (onMenuThread && backend is not null)
            {
                backend.Close();
                return;
            }
            // Only the host can supply another frame for an attached backend.
            if (!onMenuThread && attached)
                throw new InvalidOperationException(
                    "Dispose an attached menu on its host render thread, or call Stop and keep drawing until Closed completes.");

            Stop();
            if (onMenuThread) return;
            if (starting is not null && !starting.GetAwaiter().GetResult()) continue;
            Closed.GetAwaiter().GetResult();
            return;
        }
    }
}
