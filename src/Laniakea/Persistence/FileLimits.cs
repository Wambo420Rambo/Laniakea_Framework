namespace Laniakea.Persistence;

/// <summary>
/// The largest files Laniakea UI reads whole. A bigger one (a mistake, or a file made
/// to waste memory) is refused with a message instead of being read.
/// </summary>
internal static class FileLimits
{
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
        var length = new FileInfo(path).Length;
        if (length > maxBytes)
            throw new IOException($"{Path.GetFileName(path)} is {length / 1024} KB, more than the {maxBytes / 1024} KB a {what} may be");
        return File.ReadAllText(path);
    }

    /// <summary>The file's bytes.</summary>
    /// <exception cref="IOException">It is larger than <paramref name="maxBytes"/> (or can't be read).</exception>
    public static byte[] ReadBytes(string path, long maxBytes, string what)
    {
        var length = new FileInfo(path).Length;
        if (length > maxBytes)
            throw new IOException($"{Path.GetFileName(path)} is {length / 1024} KB, more than the {maxBytes / 1024} KB a {what} may be");
        return File.ReadAllBytes(path);
    }
}
