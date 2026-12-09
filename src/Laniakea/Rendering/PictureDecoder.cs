using StbImageSharp;

namespace Laniakea.Rendering;

/// <summary>
/// Reads PNG, JPG, BMP and GIF files into RGBA pixels (StbImageSharp: pure C#,
/// public domain). Only the pictures the user picks are read, and only files
/// under <see cref="Textures.MaxFileBytes"/>.
/// </summary>
internal static class PictureDecoder
{
    /// <summary>Longest side Laniakea UI will decode (a decode bomb claims a 16 MB file can be far larger decoded).</summary>
    public const int MaxDimension = 8192;

    /// <summary>Most pixels Laniakea UI will decode: 8192 × 8192 is 256 MB of RGBA, the ceiling before an image counts as unreadable.</summary>
    public const long MaxPixels = (long)MaxDimension * MaxDimension;

    /// <summary>One picture or frame: RGBA pixels, and how long a GIF frame shows.</summary>
    public sealed record Picture(byte[] Rgba, int Width, int Height, int DelayMilliseconds = 0);

    /// <summary>True for a size Laniakea UI refuses to decode (zero, negative, or past the dimension/pixel budget).</summary>
    public static bool TooBig(int width, int height) =>
        width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension || (long)width * height > MaxPixels;

    // The pixel dimensions from the header alone, without decoding the image.
    private static bool HeaderTooBig(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return ImageInfo.FromStream(stream) is { } info && TooBig(info.Width, info.Height);
    }

    /// <summary>The picture in <paramref name="bytes"/>. Throws if it isn't one Laniakea UI can read, or is too large to decode.</summary>
    public static Picture Read(byte[] bytes)
    {
        // Read the size from the header first: an oversized image never reaches the full decode.
        if (HeaderTooBig(bytes)) throw new InvalidOperationException("picture is too large to decode");
        var image = ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlueAlpha);
        if (TooBig(image.Width, image.Height)) throw new InvalidOperationException("picture is too large to decode");
        return new Picture(image.Data, image.Width, image.Height);
    }

    /// <summary>
    /// Each frame of a GIF in turn, handed to <paramref name="frame"/> (whose
    /// pixel buffer is reused for the next frame: upload it, don't keep it).
    /// Stops when <paramref name="frame"/> returns false, or at the first oversized frame.
    /// </summary>
    public static void ReadGifFrames(byte[] bytes, Func<Picture, bool> frame)
    {
        // The logical screen bounds every frame; bail before decoding one.
        if (HeaderTooBig(bytes)) return;
        using var stream = new MemoryStream(bytes, writable: false);
        foreach (var image in ImageResult.AnimatedGifFramesFromStream(stream, ColorComponents.RedGreenBlueAlpha))
            if (TooBig(image.Width, image.Height) || !frame(new Picture(image.Data, image.Width, image.Height, image.DelayInMs)))
                return;
    }

    /// <summary>True if <paramref name="bytes"/> starts like a GIF file.</summary>
    public static bool IsGif(ReadOnlySpan<byte> bytes) => bytes.StartsWith("GIF8"u8);
}
