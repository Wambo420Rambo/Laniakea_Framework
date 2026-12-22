namespace Laniakea.Persistence;

/// <summary>
/// The largest files Laniakea UI reads whole. A bigger one (a mistake, or a file made
/// to waste memory) is refused with a message instead of being read.
/// </summary>
internal static class FileLimits
{
    internal sealed class TooLargeException(string message) : IOException(message) { }

    public const long SettingsBytes = 16L * 1024 * 1024;
    public const long ConfigBytes = 4L * 1024 * 1024;
    public const long ThemeBytes = 256L * 1024;

    /// <summary>A sound file (WAV or OGG). Decoded it is several times larger, so this stays well under the sound cache.</summary>
    public const long SoundBytes = 16L * 1024 * 1024;

    // The writer uses UTF-8 without a BOM. Never replace a readable file with
    // text the corresponding reader would refuse on the next launch.
    public static string CheckedText(string text, long limit, string kind)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) > limit)
            throw new IOException($"The {kind} exceeds {limit / 1024} KB. The previous file was kept.");
        return text;
    }

    /// <summary>The file's text.</summary>
    /// <exception cref="IOException">It is larger than <paramref name="maxBytes"/> (or can't be read).</exception>
    public static string ReadText(string path, long maxBytes, string what)
    {
        using var stream = OpenBounded(path, maxBytes, what);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The file's bytes.</summary>
    /// <exception cref="IOException">It is larger than <paramref name="maxBytes"/> (or can't be read).</exception>
    public static byte[] ReadBytes(string path, long maxBytes, string what)
    {
        using var stream = OpenBounded(path, Math.Min(maxBytes, Array.MaxLength), what);
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new IOException($"{Path.GetFileName(path)} changed size while reading the {what}");
        return bytes;
    }

    private static FileStream OpenBounded(string path, long maxBytes, string what)
    {
        // Check the open file, not a path that could have been replaced before
        // the read. The Windows share mode also excludes writers during the read.
        var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            var length = stream.Length;
            if (length > maxBytes)
                throw new TooLargeException($"{Path.GetFileName(path)} is {length / 1024} KB, more than the {maxBytes / 1024} KB a {what} may be");
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}
