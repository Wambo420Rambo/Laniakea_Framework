namespace Laniakea;

// Dispose can race a fallible start. Only wait for Closed after a start
// succeeds, or take ownership of closing an app that has rolled back.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Stops the menu and waits for it to close and save. On the menu's own
    /// thread (a handler, or your render thread with <see cref="Attach"/>) it
    /// closes at once instead, since no later frame may come to do it.
    /// Before startup, disposal closes the app without starting it or saving settings.
    /// For an attached menu, dispose on the thread that called <see cref="Attach"/>
    /// before destroying its renderer. From another thread, use <see cref="Stop"/>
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
