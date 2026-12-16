using System.Collections.Concurrent;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea;

// Starting, attaching, stopping and closing.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Loads the saved settings, raises <see cref="Loaded"/>, then opens the
    /// overlay on its own thread and returns. Throws if this app is already
    /// running, or if another Laniakea UI menu runs in this process (one per process).
    /// </summary>
    /// <exception cref="InvalidOperationException">Already started, another menu runs in this process, or the same title runs elsewhere.</exception>
    public void Start()
    {
        Begin();
        _errors.Attached = false;
        var thread = new Thread(RunOverlay) { Name = "render", IsBackground = false };
        _life.Thread = thread;
        thread.Start();
    }

    /// <summary>
    /// Runs the menu inside your own ImGui program instead of Laniakea UI's overlay.
    /// Loads the saved settings and raises <see cref="Loaded"/>; then call
    /// <see cref="LaniakeaFrame.Draw"/> once per frame, on your render thread,
    /// between ImGui's <c>NewFrame</c> and <c>Render</c>. Laniakea UI calls
    /// <see cref="ILaniakeaBackend.Close"/> when the user unloads, presses the
    /// panic key or your code calls <see cref="Stop"/>; <see cref="Closed"/>
    /// completes after the final save attempt. Like <see cref="Start"/>, only
    /// one Laniakea UI menu may run per process.
    /// </summary>
    /// <exception cref="InvalidOperationException">Already started, another menu runs in this process, or the same title runs elsewhere.</exception>
    public LaniakeaFrame Attach(ILaniakeaBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        Begin(attached: true);
        _errors.Attached = true;
        MenuRuntime? runtime = null;
        try
        {
            var closing = new ClosingBackend(backend, () => runtime?.Shutdown(), () =>
            {
                Error ??= runtime?.Error;
                Finish();
            });
            runtime = new MenuRuntime(Setup, _options, _file, closing, _life.Posted);
            Wire(runtime);
            _life.Thread = Thread.CurrentThread;
            runtime.Start();
            (_runtime, _backend) = (runtime, closing);
            return new LaniakeaFrame(runtime, () => _life.IsRunning);
        }
        catch
        {
            try
            {
                if (runtime is not null) runtime.Shutdown();
                else Rendering.Textures.ReleaseAll();
            }
            catch (Exception rollbackError)
            {
                // Preserve startup as the primary error, even if the host also
                // throws while freeing one of the resources.
                Log.Error("Attach rollback could not release all resources", rollbackError);
            }
            finally
            {
                // The caller still owns its backend. Never call Close or
                // signal a completed app lifetime for a failed Attach.
                Abandon();
            }
            throw;
        }
    }

    // Start and Attach: one running menu per process and per title; settings read before the first frame.
    private void Begin(bool attached = false)
    {
        _life.Begin(attached);
        _life.Thread = Thread.CurrentThread; // Loaded can dispose without waiting on its own startup.
        try
        {
            Setup.Context.MakeCurrent(); // loading may already use it (a [Volume] row sets the master volume)
            _options.SettleFiles(); // the first write to disk: Create wrote nothing (D8)
            _file.Load();
            if (Setup.Pages?.Configs is { Autoload.Length: > 0 } configs && configs.Store.Exists(configs.Autoload)
                && configs.Store.Load(configs.Autoload) is null)
            {
                configs.Active = configs.Autoload;
                Setup.Changes.History.Clear(); // Startup is the baseline.
            }
            // The first snapshot is taken here, before any frame runs, so no
            // thread ever copies the settings while the menu edits them.
            Setup.Changes.RefreshSnapshot();
            RaiseEach("Loaded handler", Loaded);
        }
        catch
        {
            Abandon();
            throw;
        }
    }

    // A start that failed: back to "not started", so the app can be started again.
    private void Abandon()
    {
        (_runtime, _backend) = (null, null);
        Setup.Context.ReleaseCurrent();
        _life.Abandon();
    }

    /// <summary>Starts the menu (if it isn't running) and waits until it has closed and saved.</summary>
    public void Run()
    {
        if (_life.IsCreated) Start();
        Closed.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Closes the menu and the overlay (like Unload). Returns at once; wait on
    /// <see cref="Closed"/>. Does nothing while the menu isn't running (before
    /// <see cref="Start"/> or <see cref="Attach"/>, or after it closed).
    /// </summary>
    public void Stop()
    {
        // Queued before Start, the close would wait in the queue and shut the
        // menu on its very first frame; after the close nothing would run it.
        if (IsRunning) _life.TryQueue(() => _backend?.Close());
    }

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
                    Setup.Context.ReleaseCurrent();
                    _life.Close();
                }
                return;
            }
        }
        if (!IsRunning) return;
        var onMenuThread = Thread.CurrentThread == _life.Thread;
        var backend = _backend;
        if (onMenuThread && backend is not null)
        {
            backend.Close();
            return;
        }
        // Only the host can supply another frame for an attached backend.
        if (!onMenuThread && _life.IsAttached)
            throw new InvalidOperationException(
                "Dispose an attached menu on its host render thread, or call Stop and keep drawing until Closed completes.");

        Stop();
        if (!onMenuThread) Closed.GetAwaiter().GetResult();
    }

    private void Post(Action<MenuRuntime> action) => _life.Post(() =>
    {
        if (_runtime is { } runtime) action(runtime);
    });

    private void RunOverlay()
    {
        try
        {
            using var host = new Overlay.LaniakeaOverlay(Setup, _options, _file, _life.Posted);
            Wire(host.Runtime);
            (_runtime, _backend) = (host.Runtime, host);
            host.Run();
            Error = host.Runtime.Error;
        }
        catch (Exception error)
        {
            Error = error;
        }
        finally
        {
            (_runtime, _backend) = (null, null);
            Finish();
        }
    }

}
