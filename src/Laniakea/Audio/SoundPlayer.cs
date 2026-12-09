using System.Collections.Concurrent;

namespace Laniakea.Audio;

/// <summary>
/// One app's sounds: files are read and decoded once, on a background thread,
/// and played from there, so <see cref="Play"/> never blocks a frame. Decoded
/// sounds are kept up to <see cref="CacheSamples"/> samples in all; past that the
/// one used longest ago is dropped (and decoded again when it is played).
/// <see cref="Close"/> stops the thread and the device when the app closes.
/// </summary>
internal sealed class SoundPlayer
{
    /// <summary>About 64 MB of decoded sound (16-bit samples).</summary>
    public const long CacheSamples = 32L * 1024 * 1024;

    private readonly BlockingCollection<Action> _work = new();
    private readonly ConcurrentDictionary<string, SoundClip> _clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _lastUsed = new(StringComparer.OrdinalIgnoreCase); // sound thread only
    private long _uses;
    private long _cached;
    private bool _closing;
    private readonly ConcurrentDictionary<string, DateTime> _failed = new(StringComparer.OrdinalIgnoreCase); // path -> its write time when it failed
    private readonly object _gate = new();
    private Thread? _thread;
    private float _master = 1f;

    /// <summary>Where sounds go. Tests put a fake here.</summary>
    public ISoundOutput Output { get; set; } = OperatingSystem.IsWindows() ? new WaveOutput() : new SilentOutput();

    /// <summary>Files that couldn't be played, and why: shown once each as an error notice by default.</summary>
    public Action<string> Failed { get; set; } = message => Host.Notifications.Show(message, NoticeKind.Error);

    public float Master
    {
        get => Volatile.Read(ref _master);
        set => Volatile.Write(ref _master, Math.Clamp(float.IsFinite(value) ? value : 1f, 0f, 1f));
    }

    public void Play(string path, float volume)
    {
        var gain = Math.Clamp(float.IsFinite(volume) ? volume : 1f, 0f, 1f) * Master; // the master volume when asked
        Post(() =>
        {
            var clip = Load(path);
            if (clip is null || gain <= 0f) return;
            Output.Start(Scaled(clip.Samples, gain), clip.Channels, clip.Rate);
        });
    }

    public void Preload(string path) => Post(() => Load(path));

    public void StopAll() => Post(() => Output.StopAll());

    /// <summary>The app closed: sounds stop, the device and the cache are freed, the thread ends. A later Play starts again.</summary>
    public void Close() => Post(() =>
    {
        Output.StopAll();
        (Output as IDisposable)?.Dispose();
        _clips.Clear();
        _lastUsed.Clear();
        _cached = 0;
        lock (_gate) _closing = _work.Count == 0; // a Play asked for after Close keeps the thread
    });

    /// <summary>Total samples of the decoded sounds kept (for tests).</summary>
    internal long Cached => Interlocked.Read(ref _cached);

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

    // A failure is reported once and not retried while the file stays as it
    // was; a file that appears or changes later is read again.
    private SoundClip? Load(string path)
    {
        if (_clips.TryGetValue(path, out var clip))
        {
            _lastUsed[path] = ++_uses;
            return clip;
        }

        var stamp = Stamp(path);
        if (_failed.TryGetValue(path, out var failedAt) && failedAt == stamp) return null;
        try
        {
            clip = SoundDecoder.Decode(Persistence.FileLimits.ReadBytes(path, Persistence.FileLimits.SoundBytes, "sound"));
            _failed.TryRemove(path, out _);
            Keep(path, clip);
            return clip;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            Failed($"Couldn't play {Path.GetFileName(path)}: {error.Message}");
            _failed[path] = stamp;
            return null;
        }
    }

    // Adds a decoded sound to the cache and drops the ones used longest ago past the limit.
    private void Keep(string path, SoundClip clip)
    {
        _clips[path] = clip;
        _lastUsed[path] = ++_uses;
        Interlocked.Add(ref _cached, clip.Samples.Length);
        while (Interlocked.Read(ref _cached) > CacheSamples && _lastUsed.Count > 1)
        {
            var oldest = _lastUsed.MinBy(entry => entry.Value).Key;
            _lastUsed.Remove(oldest);
            if (_clips.TryRemove(oldest, out var dropped)) Interlocked.Add(ref _cached, -dropped.Samples.Length);
        }
    }

    private static DateTime Stamp(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path); // a missing file gives a fixed date
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return DateTime.MinValue;
        }
    }

    private static short[] Scaled(short[] samples, float gain)
    {
        if (gain >= 0.999f) return samples;
        var scaled = new short[samples.Length];
        for (var i = 0; i < samples.Length; i++) scaled[i] = (short)(samples[i] * gain);
        return scaled;
    }

    private void Post(Action action)
    {
        lock (_gate)
        {
            _work.Add(action);
            _closing = false;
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

            if (_work.TryTake(out var action, 15))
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
