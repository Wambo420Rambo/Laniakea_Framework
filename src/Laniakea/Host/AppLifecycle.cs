using System.Collections.Concurrent;

namespace Laniakea.Host;

/// <summary>
/// One app's start-to-close state machine, apart from what the app does in
/// each step: Created → Running → Closed (a failed start goes back to
/// Created). It owns the claims a running app holds (one running menu per
/// process, one copy per title), the queue of work for the menu thread, and
/// the rule for changes that arrive while the app closes.
/// <para>Late changes: when the app closes, <see cref="Drain"/> runs the queue
/// until it stays empty, and only then refuses more work. Until that moment
/// <see cref="TryQueue"/> accepts work, so code that runs inside the drain (a
/// handler) may wait for a thread that calls <c>Set</c>: that <c>Set</c> just
/// queues and returns. After it, work is refused and the caller applies it
/// itself, inside <see cref="LateGate"/>. The closing app holds that lock only
/// while it writes the final save (no user code runs under it), so a late
/// change never runs at the same time as the final save and never waits for a
/// handler.</para>
/// </summary>
internal sealed class AppLifecycle(object owner, string title, RuntimeIdentity? identity = null, bool singleInstance = true)
{
    private const int Created = 0, Running = 1, Closed = 2, RunningAttached = 3;

    private readonly RuntimeIdentity _identity = identity ?? RuntimeIdentity.Default;

    private readonly object _queueGate = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _state;
    private bool _drained;
    private Mutex? _instance;

    /// <summary>Work for the menu thread, run between frames (the runtime drains it).</summary>
    public ConcurrentQueue<Action> Posted { get; } = new();

    /// <summary>Held by the closing app while it writes the final save, and by a late change while it applies and saves.</summary>
    public object LateGate { get; } = new();

    /// <summary>The thread that draws the menu (Laniakea UI's render thread, or the host's with Attach), or null.</summary>
    public Thread? Thread { get; set; }

    public bool IsCreated => Volatile.Read(ref _state) == Created;

    public bool IsRunning => Volatile.Read(ref _state) is Running or RunningAttached;

    public bool IsAttached => Volatile.Read(ref _state) == RunningAttached;

    public bool IsClosed => Volatile.Read(ref _state) == Closed;

    /// <summary>True once the closing app has run its last queued work: later changes apply at once.</summary>
    public bool Drained
    {
        get
        {
            lock (_queueGate) return _drained;
        }
    }

    /// <summary>Completes once the app has closed and saved.</summary>
    public Task Completion => _closed.Task;

    /// <summary>Created → Running, with both claims.</summary>
    /// <exception cref="InvalidOperationException">Already started, another menu runs in this process, or this title runs elsewhere.</exception>
    public void Begin() => Begin(attached: false);

    public void Begin(bool attached)
    {
        // A pre-start edit already applying on its caller's thread must finish
        // before startup may load settings or publish the first snapshot.
        lock (LateGate)
        {
            if (Interlocked.CompareExchange(ref _state, attached ? RunningAttached : Running, Created) != Created)
                throw new InvalidOperationException("This menu was already started.");
        }
        if (LaniakeaContext.ClaimProcess(owner, title) is { } other)
        {
            Volatile.Write(ref _state, Created);
            throw new InvalidOperationException(
                $"Another Laniakea UI menu (\"{other}\") is already running in this process. Laniakea UI runs one menu per process: " +
                "close the other one first (Stop, Unload or the panic key), or put the second menu in its own program.");
        }

        // LaniakeaOptions.SingleInstance off: no claim, every copy starts.
        if (!singleInstance) return;
        _instance = SingleInstance.TryClaim(title, _identity);
        if (_instance is null)
        {
            LaniakeaContext.ReleaseProcess(owner);
            Volatile.Write(ref _state, Created);
            throw new InvalidOperationException($"{title} is already running. Close the other copy first (Unload or the panic key).");
        }
    }

    /// <summary>A start that failed: back to Created, claims given back, so the app can be started again.</summary>
    public void Abandon()
    {
        Thread = null;
        Release();
        Volatile.Write(ref _state, Created);
    }

    /// <summary>Queues <paramref name="work"/> for the menu thread. False when it must run now instead (not running, or already drained).</summary>
    public bool TryQueue(Action work)
    {
        lock (_queueGate)
        {
            if (!IsRunning || _drained) return false;
            Posted.Enqueue(work);
            return true;
        }
    }

    // UI and bridge work can arrive before Start, but has no receiver after shutdown.
    public void Post(Action work)
    {
        lock (_queueGate)
            if (!_drained && !IsClosed) Posted.Enqueue(work);
    }

    /// <summary>Rounds of <see cref="Drain"/> before it stops taking work from code that keeps queueing more.</summary>
    public const int MaxDrainRounds = 100;

    /// <summary>
    /// Runs the queued work until the queue stays empty, then refuses more.
    /// Call it outside <see cref="LateGate"/>. A failing item goes to <paramref name="fault"/>.
    /// </summary>
    public void Drain(Action<Exception> fault)
    {
        var dropped = 0;
        for (var round = 0; ; round++)
        {
            RunQueued(fault);
            lock (_queueGate)
            {
                if (!Posted.IsEmpty && round + 1 < MaxDrainRounds) continue;
                _drained = true;
                while (Posted.TryDequeue(out _)) dropped++;
                break;
            }
        }

        // Running callbacks under LateGate would let a recursive Set bypass the limit.
        if (dropped > 0) fault(new InvalidOperationException(
            $"Stopped after {MaxDrainRounds} shutdown rounds. Discarded {dropped} queued callbacks."));
    }

    /// <summary>Created → Closed without starting or saving the app.</summary>
    public bool TryCloseBeforeStart()
    {
        if (Interlocked.CompareExchange(ref _state, Closed, Created) != Created) return false;
        lock (_queueGate)
        {
            _drained = true;
            Posted.Clear();
        }
        return true;
    }

    /// <summary>Running → Closed: claims given back, <see cref="Completion"/> completes.</summary>
    public void Close()
    {
        Release();
        Volatile.Write(ref _state, Closed);
        _closed.TrySetResult();
    }

    private void RunQueued(Action<Exception> fault)
    {
        // Work posted by an action belongs to the next bounded round.
        var remaining = Posted.Count;
        while (remaining-- > 0 && Posted.TryDequeue(out var action))
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                fault(error);
            }
        }
    }

    private void Release()
    {
        _instance?.Dispose();
        _instance = null;
        LaniakeaContext.ReleaseProcess(owner);
    }
}
