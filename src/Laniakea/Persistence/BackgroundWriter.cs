namespace Laniakea.Persistence;

/// <summary>
/// Writes the settings file off the render thread, so a slow disk never
/// holds up a frame. One worker loop takes jobs from a queue: background
/// saves keep only the newest text per path, while a synchronous
/// <see cref="Write"/> keeps its place in line. Each write goes to a unique
/// temporary file first and is then moved over the real one, so a crash
/// mid-write never leaves half a file.
/// </summary>
internal sealed class BackgroundWriter(Action<string, string>? write = null)
{
    private sealed record Job(string Path, string Text, TaskCompletionSource<bool>? Done);

    private readonly Action<string, string> _write = write ?? WriteFile;
    private readonly object _gate = new();
    private readonly Queue<Job> _jobs = new();
    private readonly List<TaskCompletionSource<bool>> _flushes = [];
    private Task? _worker;
    private string? _failure;

    /// <summary>The problem of the last write, or null if it worked. Read from any thread.</summary>
    public string? Problem { get; private set; }

    /// <summary>Queues <paramref name="text"/> to be written to <paramref name="path"/>. Returns at once.</summary>
    public void Queue(string path, string text)
    {
        lock (_gate)
        {
            // Only the newest background text for a path waits. A synchronous
            // Write keeps its job, so its caller still learns how it went.
            DropQueued(path);
            _jobs.Enqueue(new Job(path, text, null));
            EnsureWorker();
        }
    }

    /// <summary>
    /// Queues a write, then waits until it has happened. False when the write
    /// failed or took longer than <paramref name="timeout"/>; a timed-out job
    /// stays queued and is still written once the disk comes back.
    /// </summary>
    internal bool Write(string path, string text, TimeSpan timeout)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _jobs.Enqueue(new Job(path, text, done));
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
    /// Waits until everything queued when this was called is written (and the
    /// write in flight is done), at most <paramref name="timeout"/>. False if
    /// it took longer.
    /// </summary>
    public bool Flush(TimeSpan timeout)
    {
        TaskCompletionSource<bool> waiter;
        lock (_gate)
        {
            if (_worker is null && _jobs.Count == 0) return true;
            waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _flushes.Add(waiter);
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
            }

            var written = true;
            try
            {
                _write(job.Path, job.Text);
                Problem = null;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                written = false;
                var problem = $"Couldn't save {Path.GetFileName(job.Path)}: {error.Message}";
                Problem = problem;
                lock (_gate) _failure = problem;
            }

            job.Done?.TrySetResult(written);
            lock (_gate)
            {
                if (_jobs.Count == 0) CompleteFlushes();
            }
        }
    }

    // The caller holds _gate.
    private void CompleteFlushes()
    {
        if (_flushes.Count == 0) return;
        foreach (var waiter in _flushes) waiter.TrySetResult(true);
        _flushes.Clear();
    }

    /// <summary>Writes a unique temporary file, then moves it over <paramref name="path"/>.</summary>
    public static void WriteFile(string path, string text)
    {
        var temporary = TemporaryPath(path);
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder); // a SettingsFile in a sub-folder would otherwise fail the write
            File.WriteAllText(temporary, text);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A leftover temp file is harmless; never hide the real write error.
            }
        }
    }

    /// <summary>A temp path no other write is using, even for the same target file.</summary>
    internal static string TemporaryPath(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";
}
