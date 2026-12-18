namespace Laniakea.Host;

// Run initialization and roll back failed attempts without letting their
// accepted work jump past newer changes or stranding a lifetime waiter.
internal sealed partial class AppLifecycle
{
    /// <summary>Created → Running, with both claims.</summary>
    /// <exception cref="InvalidOperationException">Already started, another menu runs in this process, or this title runs elsewhere.</exception>
    public void Begin() => Begin(attached: false);

    public void Begin(bool attached, bool trackStartup = false)
    {
        // Do not publish Running until both claims succeeded. A pre-start edit
        // already applying on its caller's thread also owns LateGate.
        lock (LateGate)
        lock (_queueGate)
        {
            if (!IsCreated) throw new InvalidOperationException("This menu was already started.");
            if (LaniakeaContext.ClaimProcess(owner, title) is { } other)
                throw new InvalidOperationException(
                    $"Another Laniakea UI menu (\"{other}\") is already running in this process. Laniakea UI runs one menu per process: " +
                    "close the other one first (Stop, Exit app or the panic key), or put the second menu in its own program.");

            try
            {
                if (singleInstance)
                    _instance = SingleInstance.TryClaim(title, _identity) ??
                        throw new InvalidOperationException($"{title} is already running. Close the other copy first (Exit app or the panic key).");
                if (trackStartup)
                {
                    var attempt = new StartupAttempt();
                    foreach (var edit in _deferredStartupEdits) attempt.Work.Enqueue((edit, StartupMode.ApplyIfFailed));
                    _deferredStartupEdits.Clear();
                    _startup = attempt;
                }
                MoveTo(attached ? LifeState.RunningAttached : LifeState.Running, nameof(Begin));
            }
            catch
            {
                Release();
                throw;
            }
        }
    }

    // One coherent observation for a caller deciding whether it may wait for Closed.
    public (bool Created, bool Running, bool Attached, Task<bool>? Starting) ObserveStart()
    {
        lock (_queueGate) return (IsCreated, IsRunning, IsAttached, _startup?.Completion.Task);
    }

    public void CompleteStartup()
    {
        lock (_queueGate)
        {
            if (_startup is not { } attempt) return;
            while (attempt.Work.TryDequeue(out var item)) Posted.Enqueue(item.Work);
            _startup = null;
            attempt.Completion.TrySetResult(true);
        }
    }

    /// <summary>A failed start settles accepted edits, or holds them for retry when persistence was not initialized.</summary>
    public void Abandon(Action<Exception>? fault = null, bool replayEdits = true, LaniakeaContext? context = null)
    {
        var dropped = 0;
        for (var round = 0; ; round++)
        {
            List<Action> apply = [];
            lock (_queueGate)
            {
                var attempt = _startup;
                while (attempt is not null && attempt.Work.TryDequeue(out var item))
                {
                    if (item.Mode == StartupMode.KeepForRetry) Posted.Enqueue(item.Work);
                    if (item.Mode != StartupMode.ApplyIfFailed) continue;
                    if (!replayEdits) _deferredStartupEdits.Enqueue(item.Work);
                    else if (round < MaxDrainRounds) apply.Add(item.Work);
                    else dropped++;
                }

                if (apply.Count == 0)
                {
                    Thread = null;
                    // Replay runs in the app's context. Clear it while we still
                    // hold the process claim, before another app can take over.
                    context?.ReleaseCurrent();
                    Release();
                    _startup = null;
                    MoveTo(LifeState.Created, nameof(Abandon));
                    attempt?.Completion.TrySetResult(false);
                    break;
                }
            }

            // User callbacks may wait for other threads to queue edits. Running
            // them outside the gate keeps that legal; a new start still cannot win.
            foreach (var work in apply)
            {
                try { work(); }
                catch (Exception error) { fault?.Invoke(error); }
            }
        }

        if (dropped > 0) fault?.Invoke(new InvalidOperationException(
            $"Discarded {dropped} queued callbacks after {MaxDrainRounds} failed-start recovery rounds."));
    }
}
