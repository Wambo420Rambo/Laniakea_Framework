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
        try
        {
            _errors.Attached = false;
            var starting = _life.ObserveStart().Starting!;
            var thread = new Thread(() =>
            {
                if (starting.GetAwaiter().GetResult()) RunOverlay();
            }) { Name = "render", IsBackground = false };
            thread.Start();
            _life.Thread = thread;
            _life.CompleteStartup();
        }
        catch
        {
            Abandon();
            throw;
        }
    }

    /// <summary>
    /// Runs the menu inside your own ImGui program instead of Laniakea UI's overlay.
    /// Loads the saved settings and raises <see cref="Loaded"/>; then call
    /// <see cref="LaniakeaFrame.Draw"/> once per frame, on your render thread,
    /// between ImGui's <c>NewFrame</c> and <c>Render</c>. Laniakea UI calls
    /// <see cref="ILaniakeaBackend.Close"/> when the user confirms Exit app, presses the
    /// panic key or your code calls <see cref="Stop"/>; <see cref="Closed"/>
    /// completes after the final save attempt. Use <see cref="LaniakeaFrame.CompleteFrame"/>
    /// after your backend submits or discards draw data so an in-frame close can free its pictures.
    /// Like <see cref="Start"/>, only one Laniakea UI menu may run per process.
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
            var closing = new ClosingBackend(backend, () => runtime?.StopDrawing(),
                () => runtime?.UsedTexturesThisFrame == true, () => runtime?.Shutdown(), () =>
                {
                    Error ??= runtime?.Error;
                    Finish();
                });
            runtime = new MenuRuntime(Setup, _options, _file, closing, _life.Posted);
            Wire(runtime);
            _life.Thread = Thread.CurrentThread;
            runtime.Start();
            (_runtime, _backend) = (runtime, closing);
            var frame = new LaniakeaFrame(runtime, closing, () => _life.IsRunning);
            _life.CompleteStartup();
            return frame;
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

    // Retrying this app after it loaded must not replace edits accepted by
    // the failed attempt with the older values on disk.
    private bool _startupBaselineLoaded;

    // Start and Attach: one running menu per process and per title; settings read before the first frame.
    private void Begin(bool attached = false)
    {
        // A monitor can be acquired twice on this thread. Starting from an
        // inline settings callback would let loading/rendering interrupt that edit.
        if (_life.IsCreated && Monitor.IsEntered(_life.LateGate))
            throw new InvalidOperationException("Finish the current settings operation before starting or attaching this app.");

        _life.Begin(attached, trackStartup: true);
        _life.Thread = Thread.CurrentThread; // Loaded can dispose without waiting on its own startup.
        try
        {
            Setup.Context.MakeCurrent(); // loading may already use it (a [Volume] row sets the master volume)
            if (!_startupBaselineLoaded)
            {
                _file.LoadStartup(_settleFiles()); // choose once at startup, then keep the loaded path on retry
                if (Setup.Pages?.Configs is { Autoload.Length: > 0 } configs && configs.Store.Exists(configs.Autoload)
                    && configs.Store.Load(configs.Autoload) is null)
                {
                    configs.Active = configs.Autoload;
                    Setup.Changes.History.Clear(); // Startup is the baseline.
                }

                _startupBaselineLoaded = true;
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
        _life.Abandon(error => Faults.Report(Setup.Context.Faults, "A change from your code during startup", error),
            replayEdits: _startupBaselineLoaded || !_file.AutoSave, context: Setup.Context);
    }

    /// <summary>Starts the menu (if it isn't running) and waits until it has closed and attempted its final save.</summary>
    public void Run()
    {
        while (true)
        {
            var (created, running, _, starting) = _life.ObserveStart();
            if (running && Thread.CurrentThread == _life.Thread)
                throw new InvalidOperationException("Run cannot wait for this app from its startup or render thread. Call Stop to close it.");
            if (created) Start();
            else if (starting is not null && !starting.GetAwaiter().GetResult()) continue;

            Closed.GetAwaiter().GetResult();
            return;
        }
    }

    /// <summary>
    /// Closes the menu and the overlay (like Exit app). Returns at once; wait on
    /// <see cref="Closed"/>. Does nothing while the menu isn't running (before
    /// <see cref="Start"/> or <see cref="Attach"/>, or after it closed).
    /// </summary>
    public void Stop()
    {
        // Queued before Start, the close would wait in the queue and shut the
        // menu on its very first frame; after the close nothing would run it.
        _life.TryQueue(() => _backend?.Close(), applyIfStartupFails: false);
    }

    private void Post(Action<MenuRuntime> action) => _life.Post(() =>
    {
        if (_runtime is { } runtime) action(runtime);
    });
}
