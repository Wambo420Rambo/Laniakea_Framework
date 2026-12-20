namespace Laniakea.Audio;

// The sound thread owns the device from the first request through teardown.
internal sealed partial class SoundPlayer
{
    private const int CloseWaitMilliseconds = 1000;
    internal const int PendingJobLimit = 256;
    private const int PendingJobByteLimit = 1024 * 1024;
    private readonly object _gate = new();
    private volatile Queue<(Action Run, long Bytes)>? _work = new(); // null when this app's player has closed
    private long _workBytes;
    private int _droppedWork;
    private Thread? _thread;

    /// <summary>
    /// Rejects new sound requests, discards pending ones and waits briefly for the
    /// worker. A stalled I/O or device call finishes and cleans up on that worker
    /// rather than holding the menu open or racing a second thread to the device.
    /// </summary>
    public void Close()
    {
        Thread? thread;
        lock (_gate)
        {
            _work = null;
            _workBytes = 0;
            _droppedWork = 0;
            thread = _thread;
            Monitor.Pulse(_gate);
        }

        if (thread is not null && thread != Thread.CurrentThread)
            thread.Join(CloseWaitMilliseconds);
    }

    /// <summary>True while the sound thread runs (for tests).</summary>
    internal bool Running
    {
        get
        {
            lock (_gate) return _thread is not null;
        }
    }

    /// <summary>Waits until everything asked so far has been done (for tests).</summary>
    internal bool Flush(TimeSpan wait)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return Post(() => done.TrySetResult()) && done.Task.Wait(wait);
    }

    private bool Post(Action action, int savedChars = 0, bool essential = false)
    {
        var bytes = 96L + savedChars * 2L;
        lock (_gate)
        {
            if (_work is not { } queue) return false;
            while (essential && queue.Count != 0 &&
                (queue.Count >= PendingJobLimit || _workBytes + bytes > PendingJobByteLimit))
            {
                _workBytes -= queue.Dequeue().Bytes;
                _droppedWork++;
            }
            if (queue.Count >= PendingJobLimit || _workBytes + bytes > PendingJobByteLimit)
            {
                _droppedWork++;
                return false;
            }
            queue.Enqueue((action, bytes));
            _workBytes += bytes;
            if (_thread is null)
            {
                _thread = new Thread(Loop) { IsBackground = true, Name = "sound" };
                _thread.Start();
            }

            Monitor.Pulse(_gate);
            return true;
        }
    }

    private bool _outputBroken, _outputReported; // sound thread only

    // A device that fails to free its finished sounds must not end the sound thread (an
    // exception here would take the process down): reported once, every sound stopped,
    // and the thread sleeps until the next request instead of retrying every 15 ms. It
    // tries again after each request; a Collect that works ends the broken state.
    private void Collect()
    {
        try
        {
            Output.Collect();
            _outputBroken = _outputReported = false;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (!_outputReported) Failed($"Sound output failed: {error.Message}");
            _outputBroken = _outputReported = true;
            try { Output.StopAll(); }
            catch (Exception stop) when (stop is not OutOfMemoryException) { }
        }
    }

    private void Loop()
    {
        try
        {
            while (_work is not null)
            {
                // While a device is open its buffers need filling every few ms;
                // otherwise sleep until another request arrives.
                var wait = Output.Busy && !_outputBroken ? 15 : Timeout.Infinite; // a broken device waits for the next request
                Action? action = null;
                int dropped;
                lock (_gate)
                {
                    if (_work?.Count == 0) Monitor.Wait(_gate, wait);
                    if (_work is not { } queue) break;
                    if (queue.TryDequeue(out var job))
                    {
                        action = job.Run;
                        _workBytes -= job.Bytes;
                    }
                    dropped = _droppedWork;
                    _droppedWork = 0;
                }

                if (dropped > 0) Failed($"Audio skipped {dropped} pending requests while its worker was behind.");
                if (action is not null)
                {
                    try
                    {
                        action();
                    }
                    catch (Exception error) when (error is not OutOfMemoryException)
                    {
                        Failed($"Sound failed: {error.Message}");
                    }
                }

                if (_work is not null) Collect();
            }
        }
        finally
        {
            try
            {
                try { Output.StopAll(); }
                finally { (Output as IDisposable)?.Dispose(); }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                Failed($"Sound shutdown failed: {error.Message}");
            }
            finally
            {
                _clips.Clear();
                _lastUsed.Clear();
                _failed.Clear();
                Interlocked.Exchange(ref _cached, 0);
                lock (_gate) _thread = null;
            }
        }
    }
}
