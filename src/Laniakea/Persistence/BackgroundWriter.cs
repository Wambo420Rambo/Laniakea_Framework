namespace Laniakea.Persistence;

/// <summary>
/// Writes the settings file off the render thread, so a slow disk never
/// holds up a frame. One worker loop takes jobs from a queue: background
/// saves keep only the newest text per path, while a synchronous
/// <see cref="Write"/> keeps its place in line. Each write goes to a unique
/// temporary file first and is then moved over the real one, so a crash
/// mid-write never leaves half a file.
/// </summary>
internal sealed partial class BackgroundWriter(Action<string, string>? write = null, Action? beforeMove = null)
{
    private sealed record Job(long Seq, string Path, string Text, TaskCompletionSource<bool>? Done);

    private readonly object _gate = new();
    private readonly Queue<Job> _jobs = new();
    // Each Flush waits for the jobs queued before it (by sequence number), not for an empty queue.
    private readonly List<(long Upto, TaskCompletionSource<bool> Waiter)> _flushes = [];
    private long _seq;
    private long? _inFlight;
    private Task? _worker;
    private string? _failure;

    /// <summary>The problem of the last write, or null if it worked. Read from any thread.</summary>
    public string? Problem => _problem;
    private volatile string? _problem;
    public bool Busy { get { lock (_gate) return _worker is not null; } }
    internal int WaitingFlushes { get { lock (_gate) return _flushes.Count; } }

    /// <summary>Queues <paramref name="text"/> to be written to <paramref name="path"/>. Returns at once.</summary>
    public void Queue(string path, string text)
    {
        lock (_gate)
        {
            if (_retired) return;
            // Only the newest background text for a path waits. A synchronous
            // Write keeps its job, so its caller still learns how it went.
            DropQueued(path);
            _jobs.Enqueue(new Job(++_seq, path, text, null));
            EnsureWorker();
        }
    }

    /// <summary>
    /// Queues a write, then waits until it has happened. False when the write
    /// failed or took longer than <paramref name="timeout"/>; a timed-out job
    /// stays queued until the disk comes back or the owner retires the writer.
    /// </summary>
    internal bool Write(string path, string text, TimeSpan timeout) => Write(path, text, timeout, out _);

    internal bool Write(string path, string text, TimeSpan timeout, out Task<bool> completion)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        completion = done.Task;
        lock (_gate)
        {
            if (_retired)
            {
                done.SetResult(false);
                return false;
            }
            _jobs.Enqueue(new Job(++_seq, path, text, done));
            EnsureWorker();
        }

        try
        {
            return done.Task.Wait(timeout) && done.Task.Result;
        }
        catch (AggregateException)
        {
            return false;
        }
    }

    /// <summary>A failure since the last call (then cleared), so the caller can try again later.</summary>
    public string? TakeFailure()
    {
        lock (_gate)
        {
            var failure = _failure;
            _failure = null;
            return failure;
        }
    }

    /// <summary>
    /// Waits until everything queued when this was called is written (or replaced
    /// by a newer text for the same path), at most <paramref name="timeout"/>.
    /// Jobs queued later don't hold it up. False if it took longer.
    /// </summary>
    public bool Flush(TimeSpan timeout)
    {
        TaskCompletionSource<bool> waiter;
        lock (_gate)
        {
            if (_worker is null && _jobs.Count == 0) return true;
            waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _flushes.Add((_seq, waiter));
        }

        try
        {
            return waiter.Task.Wait(timeout);
        }
        catch (AggregateException)
        {
            return true; // a failed write is reported through Problem
        }
    }

    // The caller holds _gate.
    private void EnsureWorker()
    {
        if (_worker is null) _worker = Task.Run(Work);
    }

    // The caller holds _gate.
    private void DropQueued(string path)
    {
        if (_jobs.Count == 0) return;
        var kept = new List<Job>(_jobs.Count);
        foreach (var job in _jobs)
            if (job.Done is not null || !string.Equals(job.Path, path, StringComparison.Ordinal))
                kept.Add(job);
        _jobs.Clear();
        foreach (var job in kept) _jobs.Enqueue(job);
    }

    private void Work()
    {
        while (true)
        {
            Job job;
            lock (_gate)
            {
                if (_jobs.Count == 0)
                {
                    _worker = null; // under the lock: a Queue after this starts a new worker
                    CompleteFlushes();
                    return;
                }

                job = _jobs.Dequeue();
                _inFlight = job.Seq;
            }

            var written = true;
            try
            {
                if (_retired) written = false;
                else
                {
                    if (write is null) WriteFile(job.Path, job.Text, beforeMove, MoveWhileOwned);
                    else write(job.Path, job.Text); // test-supplied writer
                    _problem = null;
                    Interlocked.Increment(ref _successfulWrites);
                }
            }
            catch (OperationCanceledException) when (_retired)
            {
                written = false;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                written = false;
                var problem = $"Couldn't save {Path.GetFileName(job.Path)}: {error.Message}";
                _problem = problem;
                lock (_gate) _failure = problem;
            }

            job.Done?.TrySetResult(written);
            lock (_gate)
            {
                _inFlight = null;
                CompleteFlushes();
                if (_jobs.Count != 0) continue;
                // Publish idle before waking a caller that checks the save status.
                _worker = null;
                CompleteFlushes();
                return;
            }
        }
    }

    // The caller holds _gate.
    private void CompleteFlushes()
    {
        if (_flushes.Count == 0) return;
        // Jobs leave the queue in order, so the oldest one still waiting or in flight
        // is the first that a flush can still be waiting for.
        var oldest = _inFlight ?? (_jobs.Count > 0 ? _jobs.Peek().Seq : long.MaxValue);
        _flushes.RemoveAll(flush =>
        {
            if (flush.Upto >= oldest) return false;
            flush.Waiter.TrySetResult(true);
            return true;
        });
    }
}
