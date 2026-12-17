namespace Laniakea.Persistence;

// The write itself: a temporary file, flushed to the disk, then moved over the real one.
internal sealed partial class BackgroundWriter
{
    /// <summary>
    /// Writes a unique temporary file, flushes it to the disk, then moves it over
    /// <paramref name="path"/>. The flush comes first so a power loss can't leave
    /// the rename on disk with an empty or half-written file behind it (F7).
    /// </summary>
    public static void WriteFile(string path, string text) => WriteFile(path, text, null);

    /// <param name="beforeMove">The test seam: runs between the flush and the rename (a crash there must leave the old file).</param>
    internal static void WriteFile(string path, string text, Action? beforeMove) =>
        WriteFile(path, System.Text.Encoding.UTF8.GetBytes(text), overwrite: true, beforeMove);

    internal static void WriteFile(string path, ReadOnlySpan<byte> bytes, bool overwrite, Action? beforeMove = null) =>
        PublishFile(path, bytes, null, overwrite, beforeMove);

    internal static void CopyFile(string path, Stream source, bool overwrite, Action? beforeMove = null) =>
        PublishFile(path, default, source, overwrite, beforeMove);

    private static void PublishFile(string path, ReadOnlySpan<byte> bytes, Stream? source, bool overwrite, Action? beforeMove)
    {
        var temporary = TemporaryPath(path);
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder); // a SettingsFile in a sub-folder would otherwise fail the write
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                if (source is null) stream.Write(bytes);
                else source.CopyTo(stream);
                stream.Flush(flushToDisk: true);
            }

            beforeMove?.Invoke();
            File.Move(temporary, path, overwrite);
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
