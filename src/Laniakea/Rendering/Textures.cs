using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>
/// Pictures loaded from disk onto the GPU, by file path, for the profile
/// picture, picture rows and the menu background. Loaded on first use, on the
/// render thread. An animated GIF is uploaded frame by frame and plays
/// (see <see cref="AnimatedFrames"/>). A file that can't be shown is not tried
/// again until it changes on disk.
/// </summary>
internal static class Textures
{
    /// <summary>Bigger files are not decoded (a profile picture never needs this much).</summary>
    public const long MaxFileBytes = 16L * 1024 * 1024;

    /// <summary>One app's pictures and the backend that made them (kept in its <see cref="Host.LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public readonly Dictionary<string, Entry> Loaded = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<IntPtr> ToRemove = [];
        public ILaniakeaBackend? Backend;
        public long CachedBytes, Access, PreviousFrame;
    }

    private static State S => Host.LaniakeaContext.Current.Textures;

    /// <summary>How often a picture that failed is checked for a change on disk.</summary>
    private const long RecheckMilliseconds = 2000;

    // Loaded: Handle/Size set (Animation too for a GIF). Failed: FailedStamp = the file's size and time when it failed (0 = missing).
    // Permanent: a failure that must never be retried (a network path: re-stamping it would contact the share again).
    internal sealed record Entry(IntPtr Handle, Vector2 Size, (long, DateTime)? FailedStamp, long CheckedAt = 0,
        AnimatedFrames? Animation = null, bool Permanent = false)
    {
        internal long Used;
        public long Bytes => (long)Size.X * (long)Size.Y * 4 * (Animation?.Count ?? 1);
    }

    internal const int MaxEntries = 128;
    internal const long MaxCachedBytes = AnimatedFrames.MaxBytes;

    /// <summary>Called once by the host, before the first frame.</summary>
    public static void Attach(ILaniakeaBackend backend)
    {
        ReleaseAll();
        S.Backend = backend;
    }

    /// <summary>
    /// Frees every picture this app made, with the backend that made it, and
    /// forgets the backend. Called when the app closes, before the backend goes away.
    /// </summary>
    public static void ReleaseAll()
    {
        var s = S;
        var backend = s.Backend;
        List<IntPtr>? handles = null;
        if (backend is not null)
        {
            handles = [.. s.ToRemove];
            foreach (var entry in s.Loaded.Values)
            {
                if (entry.FailedStamp is not null) continue;
                if (entry.Animation is { } animation) handles.AddRange(animation.Handles);
                else handles.Add(entry.Handle);
            }
        }

        // Detach before invoking the host, so failure or reentrancy cannot
        // leave stale handles registered for a later shutdown or attach retry.
        s.ToRemove.Clear();
        s.Loaded.Clear();
        s.CachedBytes = s.Access = s.PreviousFrame = 0;
        s.Backend = null;

        if (backend is null || handles is null) return;
        List<Exception>? failures = null;
        foreach (var handle in handles)
        {
            try { backend.DestroyTexture(handle); }
            catch (Exception error) { (failures ??= []).Add(error); }
        }

        if (failures is { Count: 1 })
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
        if (failures is not null)
            throw new AggregateException("The backend could not destroy all Laniakea textures.", failures);
    }

    /// <summary>
    /// Called by the host at the start of each frame: frees pictures dropped
    /// last frame. Freeing waits a frame because the old picture may already
    /// be in the frame being drawn (the sidebar draws it before the editor).
    /// </summary>
    public static void BeginFrame()
    {
        var s = S;
        // Keep the entire visible set resident, even on a page displaying
        // more pictures than the idle cache can hold. Evict old paths first.
        if (s.Loaded.Count > MaxEntries || s.CachedBytes > MaxCachedBytes)
        {
            foreach (var pair in s.Loaded.OrderBy(pair => pair.Value.Used))
            {
                if (pair.Value.Used > s.PreviousFrame ||
                    (s.Loaded.Count <= MaxEntries && s.CachedBytes <= MaxCachedBytes)) break;
                Forget(pair.Key);
            }
        }
        s.PreviousFrame = s.Access;
        foreach (var handle in s.ToRemove)
            s.Backend?.DestroyTexture(handle);
        s.ToRemove.Clear();
    }

    /// <summary>The picture at <paramref name="path"/>, or false if there is none or it can't be shown.</summary>
    public static bool TryGet(string? path, out IntPtr handle, out Vector2 size)
    {
        handle = IntPtr.Zero;
        size = Vector2.Zero;
        var s = S;
        if (s.Backend is not { } backend || string.IsNullOrWhiteSpace(path))
            return false;
        var Loaded = s.Loaded;

        var now = Environment.TickCount64;
        if (!Loaded.TryGetValue(path, out var entry))
        {
            Loaded[path] = entry = Load(backend, path, now);
            s.CachedBytes += entry.Bytes;
        }
        else if (entry.FailedStamp is { } stamp && !entry.Permanent && now - entry.CheckedAt >= RecheckMilliseconds)
        {
            Loaded[path] = entry = stamp == Stamp(path) ? entry with { CheckedAt = now } : Load(backend, path, now);
            s.CachedBytes += entry.Bytes;
        }

        entry.Used = ++s.Access;
        if (entry.FailedStamp is not null) return false;
        handle = entry.Animation?.At(now) ?? entry.Handle;
        size = entry.Size;
        return true;
    }

    /// <summary>For tests: true if the path is loaded and failed permanently (never retried), false if retryable, null if not loaded.</summary>
    internal static bool? FailedPermanently(string path) =>
        S.Loaded.TryGetValue(path, out var entry) && entry.FailedStamp is not null ? entry.Permanent : null;

    /// <summary>Drops the picture at <paramref name="path"/> (it was replaced or removed). It is freed next frame.</summary>
    public static void Forget(string? path)
    {
        var s = S;
        if (string.IsNullOrWhiteSpace(path) || !s.Loaded.Remove(path, out var entry)) return;
        s.CachedBytes -= entry.Bytes;
        var ToRemove = s.ToRemove;
        if (entry.FailedStamp is not null) return;
        if (entry.Animation is { } animation) ToRemove.AddRange(animation.Handles);
        else ToRemove.Add(entry.Handle);
    }

    private static Entry Load(ILaniakeaBackend backend, string path, long now)
    {
        // Never a network path: a picture value can come from a stranger's config code (see PictureFiles.IsRemote).
        // Permanent so it is never re-stamped — a FileInfo on a UNC path contacts the share and leaks credentials.
        if (PictureFiles.IsRemote(path)) return new Entry(IntPtr.Zero, Vector2.Zero, (0, DateTime.MinValue), now, Permanent: true);
        var stamp = Stamp(path);
        var failed = new Entry(IntPtr.Zero, Vector2.Zero, stamp, now);
        if (stamp.Item1 is <= 0 or > MaxFileBytes) return failed;
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.LongLength > MaxFileBytes) return failed;
            if (PictureDecoder.IsGif(bytes) && AnimatedFrames.Load(backend, bytes) is { } animation)
                return new Entry(animation.First, animation.Size, null, Animation: animation);

            var picture = PictureDecoder.Read(bytes);
            if (picture.Width <= 0 || picture.Height <= 0) return failed;
            var handle = backend.CreateTexture(picture.Rgba, picture.Width, picture.Height);
            return new Entry(handle, new Vector2(picture.Width, picture.Height), null);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Not a picture Laniakea UI can read, or the file went away: show the default avatar.
            return failed;
        }
    }

    // Size and last write time; (0, MinValue) for a missing file. A change means "try again".
    private static (long, DateTime) Stamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? (info.Length, info.LastWriteTimeUtc) : (0, DateTime.MinValue);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (0, DateTime.MinValue);
        }
    }
}
