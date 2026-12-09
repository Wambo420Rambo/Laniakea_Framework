namespace Laniakea;

/// <summary>How serious a <see cref="LaniakeaLog"/> line is.</summary>
public enum LogLevel
{
    /// <summary>Something happened.</summary>
    Info,
    /// <summary>Something looks wrong but the app goes on.</summary>
    Warn,
    /// <summary>Something failed.</summary>
    Error,
}

/// <summary>One line of the log.</summary>
/// <param name="time">When it was written (local time).</param>
/// <param name="level">How serious it is.</param>
/// <param name="text">What was written.</param>
public sealed class LogEntry(DateTime time, LogLevel level, string text)
{
    /// <summary>When it was written (local time).</summary>
    public DateTime Time { get; init; } = time;

    /// <summary>How serious it is.</summary>
    public LogLevel Level { get; init; } = level;

    /// <summary>What was written.</summary>
    public string Text { get; init; } = text;

    /// <summary>"14:03:52  WARN  text", made once.</summary>
    public string Line { get; } = $"{time:HH:mm:ss}  {level switch { LogLevel.Warn => "WARN ", LogLevel.Error => "ERROR", _ => "INFO " }}  {text}";

    /// <summary>The exception behind an <see cref="LogLevel.Error"/> line (type, message and stack trace), or null. The log file gets it under the line.</summary>
    public string? Details { get; init; }

    /// <summary>The same as <see cref="Line"/>.</summary>
    public override string ToString() => Line;
}

/// <summary>
/// The app's log: <c>menu.Log.Info("Connected")</c>. Keeps the last
/// <see cref="LaniakeaOptions.LogSize"/> lines in memory, shows them on a Log
/// page when <see cref="LaniakeaOptions.LogPage"/> is on, and appends them to
/// <see cref="LaniakeaOptions.LogFile"/> when set. Safe from any thread; writing
/// never waits for the disk. (Crashes still go to error.log as before.)
/// </summary>
public sealed class LaniakeaLog
{
    private readonly object _gate = new();
    private readonly LogEntry[] _ring;
    private readonly string? _file;
    private int _next;
    private int _count;
    private Task _writing = Task.CompletedTask;

    /// <summary>
    /// The log file's size limit: past it the file becomes <c>&lt;name&gt;.1</c> (replacing the
    /// one before) and a new file starts, so a long session can't fill the disk. The test seam.
    /// </summary>
    internal long MaxFileBytes = 10 * 1024 * 1024;

    internal LaniakeaLog(int size, string? file)
    {
        _ring = new LogEntry[Math.Clamp(size, 10, 100_000)];
        _file = file;
    }

    /// <summary>Runs for every line, on the thread that wrote it.</summary>
    public event Action<LogEntry>? Written;

    /// <summary>Writes an information line.</summary>
    public void Info(string text) => Write(LogLevel.Info, text);

    /// <summary>Writes a warning.</summary>
    public void Warn(string text) => Write(LogLevel.Warn, text);

    /// <summary>
    /// Writes an error, with the exception's type and message when given; its
    /// stack trace is kept in <see cref="LogEntry.Details"/> and written to the log file.
    /// </summary>
    public void Error(string text, Exception? error = null) =>
        Add(new LogEntry(DateTime.Now, LogLevel.Error, error is null ? text : $"{text}: {error.GetType().Name}: {error.Message}")
        {
            Details = error?.ToString(),
        });

    /// <summary>Writes a line.</summary>
    public void Write(LogLevel level, string text) => Add(new LogEntry(DateTime.Now, level, text ?? ""));

    private void Add(LogEntry entry)
    {
        lock (_gate)
        {
            _ring[_next] = entry;
            _next = (_next + 1) % _ring.Length;
            _count = Math.Min(_count + 1, _ring.Length);
            if (_file is { } file)
            {
                var limit = MaxFileBytes;
                _writing = _writing.ContinueWith(_ => Append(file, entry.Details is null ? entry.Line : entry.Line + Environment.NewLine + entry.Details, limit),
                    TaskScheduler.Default);
            }
        }

        try
        {
            Written?.Invoke(entry);
        }
        catch (Exception)
        {
            // A handler that throws must not break the code that wrote the line
            // (reporting it here would only write another line to the same handler).
        }
    }

    /// <summary>The lines kept, oldest first.</summary>
    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            var list = new List<LogEntry>();
            CopyTo(list);
            return list;
        }
    }

    /// <summary>Forgets the lines kept in memory (the file keeps them).</summary>
    public void Clear()
    {
        lock (_gate) (_next, _count) = (0, 0);
    }

    /// <summary>Waits until every line so far is in the file (for tests and closing).</summary>
    internal bool Flush(TimeSpan wait)
    {
        Task writing;
        lock (_gate) writing = _writing;
        try
        {
            return writing.Wait(wait);
        }
        catch (AggregateException)
        {
            return false; // a failed append is already reported through its own path; closing must continue
        }
    }

    /// <summary>The lines, oldest first, into a list kept by the caller (no allocation once it is big enough).</summary>
    internal void CopyTo(List<LogEntry> into)
    {
        into.Clear();
        lock (_gate)
        {
            var start = (_next - _count + _ring.Length) % _ring.Length;
            for (var i = 0; i < _count; i++) into.Add(_ring[(start + i) % _ring.Length]);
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
