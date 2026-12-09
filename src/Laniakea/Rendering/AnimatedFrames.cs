using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>
/// The frames of an animated GIF on the GPU, one texture each, and which one
/// to show at a given time. Frames past <see cref="MaxBytes"/> of pixels are
/// left out, so a huge GIF plays its start on a loop instead of using up video memory.
/// </summary>
internal sealed class AnimatedFrames
{
    /// <summary>Pixel memory all frames of one GIF may take on the GPU.</summary>
    public const long MaxBytes = 256L * 1024 * 1024;

    // Browsers show frames with no or a tiny delay at 100 ms; so does this.
    private const int DefaultDelayMilliseconds = 100;
    private const int MinDelayMilliseconds = 20;

    private readonly IntPtr[] _handles;
    private readonly long[] _endsAt; // each frame's end, in ms from the start of the loop

    private AnimatedFrames(IntPtr[] handles, long[] endsAt, Vector2 size)
    {
        _handles = handles;
        _endsAt = endsAt;
        Size = size;
    }

    public Vector2 Size { get; }

    public IntPtr First => _handles[0];

    /// <summary>Every frame's texture (to free them).</summary>
    public IReadOnlyList<IntPtr> Handles => _handles;

    public int Count => _handles.Length;

    /// <summary>The frame to show at <paramref name="milliseconds"/> (any clock; the loop wraps).</summary>
    public IntPtr At(long milliseconds) => _handles[IndexAt(_endsAt, milliseconds)];

    internal static int IndexAt(long[] endsAt, long milliseconds)
    {
        var t = ((milliseconds % endsAt[^1]) + endsAt[^1]) % endsAt[^1];
        var index = Array.BinarySearch(endsAt, t);
        return index >= 0 ? Math.Min(index + 1, endsAt.Length - 1) : ~index;
    }

    /// <summary>Uploads every frame of the GIF in <paramref name="bytes"/>; null when it has only one frame.</summary>
    public static AnimatedFrames? Load(ILaniakeaBackend backend, byte[] bytes)
    {
        var handles = new List<IntPtr>();
        var endsAt = new List<long>();
        var size = Vector2.Zero;
        long time = 0, used = 0;

        try
        {
            PictureDecoder.ReadGifFrames(bytes, frame =>
            {
                var frameBytes = (long)frame.Width * frame.Height * 4;
                if (handles.Count > 0 && used + frameBytes > MaxBytes) return false;
                handles.Add(backend.CreateTexture(frame.Rgba.AsSpan(0, (int)frameBytes), frame.Width, frame.Height));
                used += frameBytes;
                size = new Vector2(frame.Width, frame.Height);
                time += frame.DelayMilliseconds < MinDelayMilliseconds ? DefaultDelayMilliseconds : frame.DelayMilliseconds;
                endsAt.Add(time);
                return true;
            });
        }
        catch
        {
            foreach (var handle in handles) backend.DestroyTexture(handle);
            throw;
        }

        if (handles.Count >= 2) return new AnimatedFrames([.. handles], [.. endsAt], size);
        foreach (var handle in handles) backend.DestroyTexture(handle);
        return null;
    }
}
