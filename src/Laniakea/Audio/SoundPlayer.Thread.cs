using System.Collections.Concurrent;

namespace Laniakea.Audio;

// The sound thread: its queue, Play staying non-blocking, and closing before the app closes.
internal sealed partial class SoundPlayer
{
    private readonly BlockingCollection<Action> _work = new();
    private bool _closing;
    private readonly object _gate = new();
    private readonly object _closeGate = new();
    private Thread? _thread;

    /// <summary>The app closed: sounds stop, the device and the cache are freed and the sound thread ends before this returns. A later Play starts again.</summary>
    public void Close()
    {
        lock (_closeGate)
        {
            Thread? thread;
            lock (_gate)
            {
                _closing = true;
                if (_thread is not null) _work.Add(static () => { });
                thread = _thread;
            }

            if (thread is not null && thread != Thread.CurrentThread) thread.Join();

            Output.StopAll();
            (Output as IDisposable)?.Dispose();
            _clips.Clear();
            _lastUsed.Clear();
            _cached = 0;

            lock (_gate)
            {
                if (thread is not null && thread != Thread.CurrentThread && ReferenceEquals(_thread, thread)) _thread = null;
                _closing = false;
                Monitor.PulseAll(_gate);
            }
        }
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
        using var done = new ManualResetEventSlim();
        Post(done.Set);
        return done.Wait(wait);
    }

    private void Post(Action action)
    {
        lock (_gate)
        {
            while (_closing)
            {
                // The sound thread cannot wait for its own exit; a request from it during Close is dropped.
                if (Thread.CurrentThread == _thread) return;
                Monitor.Wait(_gate);
            }
            _work.Add(action);
            if (_thread is null)
            {
                _thread = new Thread(Loop) { IsBackground = true, Name = "sound" };
                _thread.Start();
            }
        }
    }

    private void Loop()
    {
        while (true)
        {
            lock (_gate)
            {
                // Closed and nothing new asked for: the thread ends (Post starts another).
                if (_closing && _work.Count == 0)
                {
                    _thread = null;
                    return;
                }
            }

            // While a device is open the buffers need filling every few ms; otherwise the
            // thread sleeps until a sound is asked for (no wake-ups while silent).
            if (_work.TryTake(out var action, Output.Busy ? 15 : Timeout.Infinite))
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

            Output.Collect();
        }
    }
}
