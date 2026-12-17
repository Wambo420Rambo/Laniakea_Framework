namespace Laniakea.Rendering;

internal static partial class Textures
{
    /// <summary>Called once by the host, before the first frame.</summary>
    public static void Attach(ILaniakeaBackend backend, bool trackFrameUse = false)
    {
        ReleaseAll();
        var s = S;
        s.Backend = backend;
        s.AcceptsReads = true;
        s.TrackFrameUse = trackFrameUse;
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
        s.Evictable.Clear();
        s.Loaded.Clear();
        s.CachedBytes = s.Access = s.PreviousFrame = 0;
        s.Backend = null;
        s.TrackFrameUse = false;
        s.LastFrameUsed = null;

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
}
