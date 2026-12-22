namespace Laniakea.Persistence;

// Publication and retirement: flush a temporary file, then replace the destination while it is still owned.
internal sealed partial class BackgroundWriter
{
    internal bool KeepPrevious { get; init; }
    private readonly object _publishGate = new();
    private volatile bool _retired;
    private long _lastPublished; // covered by _publishGate, set only after rename succeeds
    private long _successfulWrites;
    internal long SuccessfulWrites => Interlocked.Read(ref _successfulWrites);

    /// <summary>
    /// Ends this app's write ownership without waiting for a stalled file
    /// preparation. A rename already committing settles before this returns;
    /// otherwise an incomplete old write cannot replace a successor's data.
    /// </summary>
    internal bool Retire()
    {
        lock (_publishGate)
        lock (_gate)
        {
            var abandoned = _jobs.Count > 0 || _inFlight is { } sequence && sequence > _lastPublished;
            _retired = true;
            while (_jobs.TryDequeue(out var job)) job.Done?.TrySetResult(false);
            CompleteFlushes();
            return abandoned;
        }
    }

    private void MoveWhileOwned(string temporary, string path, bool overwrite)
    {
        lock (_publishGate)
        {
            if (_retired) throw new OperationCanceledException("The settings writer has retired.");
            if (KeepPrevious && overwrite)
            {
                if (File.Exists(path)) File.Replace(temporary, path, path + ".laniakea.bak");
                else File.Move(temporary, path, overwrite: false);
            }
            else File.Move(temporary, path, overwrite);
            // This worker owns the in-flight slot until it leaves the write.
            _lastPublished = _inFlight.GetValueOrDefault();
            // The retirement gate must observe publication and its success together.
            _problem = null;
        }
    }

    /// <summary>
    /// Writes a unique temporary file, flushes it to the disk, then moves it over
    /// <paramref name="path"/>. The flush comes first so a power loss can't leave
    /// the rename on disk with an empty or half-written file behind it.
    /// </summary>
    public static void WriteFile(string path, string text) => WriteFile(path, text, null);

    /// <param name="beforeMove">The test seam: runs between the flush and the rename (a crash there must leave the old file).</param>
    internal static void WriteFile(string path, string text, Action? beforeMove) =>
        WriteFile(path, text, beforeMove, null);

    private static void WriteFile(string path, string text, Action? beforeMove, Action<string, string, bool>? publish) =>
        PublishFile(path, System.Text.Encoding.UTF8.GetBytes(text), null, overwrite: true, beforeMove, publish);

    internal static void WriteFile(string path, ReadOnlySpan<byte> bytes, bool overwrite, Action? beforeMove = null) =>
        PublishFile(path, bytes, null, overwrite, beforeMove);

    internal static void WriteFile(string path, string text, bool overwrite) =>
        WriteFile(path, System.Text.Encoding.UTF8.GetBytes(text), overwrite);

    internal static void ReplaceFile(string path, string text) =>
        WriteFile(path, text, null, static (temporary, target, _) => File.Replace(temporary, target, null));

    internal static void CopyFile(string path, Stream source, bool overwrite, Action? beforeMove = null) =>
        PublishFile(path, default, source, overwrite, beforeMove);

    private static void PublishFile(string path, ReadOnlySpan<byte> bytes, Stream? source, bool overwrite, Action? beforeMove,
        Action<string, string, bool>? publish = null)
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
            if (publish is null) File.Move(temporary, path, overwrite);
            else publish(temporary, path, overwrite);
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
