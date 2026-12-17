namespace Laniakea;

// A single bounded asynchronous writer. Console/listener behavior is owned
// by LaniakeaLog and does not wait for storage.
public sealed partial class LaniakeaLog
{
    internal const int PendingFileEntryLimit = 512;
    private const int PendingFileByteLimit = 1024 * 1024;
    private readonly Queue<LogEntry> _pendingFile = new();
    private readonly Action<string, string, long> _append;
    private Task? _writing;
    private int _pendingBytes;
    private long _fileDrops;

    /// <summary>
    /// The log file's size limit: past it the file becomes <c>&lt;name&gt;.1</c> (replacing the
    /// one before) and a new file starts, so a long session can't fill the disk. The test seam.
    /// </summary>
    internal long MaxFileBytes = 10 * 1024 * 1024;

    // Called under _gate.
    private void EnqueueFile(string file, LogEntry entry, int bytes)
    {
        if (_pendingFile.Count >= PendingFileEntryLimit || _pendingBytes + bytes > PendingFileByteLimit)
            _fileDrops++;
        else
        {
            _pendingFile.Enqueue(entry);
            _pendingBytes += bytes;
        }
        _writing ??= Task.Run(() => DrainFile(file));
    }

    /// <summary>Waits for the best-effort file queue to drain (for tests and closing).</summary>
    internal bool Flush(TimeSpan wait)
    {
        Task? writing;
        lock (_gate) writing = _writing;
        try
        {
            return writing is null || writing.Wait(wait);
        }
        catch (AggregateException)
        {
            return false; // a failed append is already reported through its own path; closing must continue
        }
    }

    private void DrainFile(string file)
    {
        while (true)
        {
            LogEntry? entry;
            long dropped = 0;
            lock (_gate)
            {
                if (_pendingFile.TryDequeue(out entry)) _pendingBytes -= Bytes(entry);
                else if (_fileDrops != 0)
                {
                    dropped = _fileDrops;
                    _fileDrops = 0;
                }
                else
                {
                    _writing = null;
                    return;
                }
            }

            var line = entry is null
                ? $"{DateTime.Now:HH:mm:ss}  WARN   File log skipped {dropped} lines while writing was behind."
                : entry.Details is null ? entry.Line : entry.Line + Environment.NewLine + entry.Details;
            try { _append(file, line, MaxFileBytes); }
            catch (Exception error) when (error is not OutOfMemoryException) { /* Best effort; continue the queue. */ }
        }
    }

    private static void Append(string file, string line, long maxBytes)
    {
        try
        {
            var folder = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder); // a LogFile in a sub-folder would otherwise write nothing
            if (new FileInfo(file) is { Exists: true } info && info.Length >= maxBytes) File.Move(file, file + ".1", overwrite: true);
            File.AppendAllText(file, line + Environment.NewLine);
        }
        catch (Exception)
        {
            // A log that can't be written must not take the app down, nor stop the lines after it.
        }
    }
}
