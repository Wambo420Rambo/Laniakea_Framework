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
public sealed partial class LaniakeaLog
{
    private readonly object _gate = new();
    private readonly LogEntry[] _ring;
    private readonly string? _file;
    private int _next;
    private int _count;
    private const int EntryChars = 4096;
    private const int MemoryByteLimit = 4 * 1024 * 1024;
    private int _ringBytes;

    internal LaniakeaLog(int size, string? file, Action<string, string, long>? append = null)
    {
        _ring = new LogEntry[Math.Clamp(size, 10, 100_000)];
        _file = file;
        _append = append ?? Append;
    }

    /// <summary>
    /// Runs on the thread that writes the line: often the menu thread, but the bridge writes
    /// from its pipe threads and a <c>Set</c> from yours, so a handler that touches the UI
    /// must hand the work over itself. The final settings-save failure during shutdown is
    /// logged without calling subscribers.
    /// </summary>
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
        Add(new LogEntry(DateTime.Now, LogLevel.Error, Clip(error is null ? text : $"{text}: {error.GetType().Name}: {error.Message}"))
        {
            Details = error is null ? null : Clip(error.ToString()),
        });

    /// <summary>Writes a line.</summary>
    public void Write(LogLevel level, string text) => Add(new LogEntry(DateTime.Now, level, Clip(text ?? "")));

    private static string Clip(string text) => text.Length <= EntryChars ? text : text[..(EntryChars - 3)] + "...";
    private static int Bytes(LogEntry entry) => 128 + (entry.Line.Length + entry.Text.Length + (entry.Details?.Length ?? 0)) * 2;

    // Keep an immediately inspectable final outcome without invoking subscriber code.
    internal void RecordUnreadableValue(string key) =>
        Add(new LogEntry(DateTime.Now, LogLevel.Warn,
            Clip($"Could not load saved key '{key.ReplaceLineEndings(" ")}'. Keeping its original JSON until edited.")), notify: false);

    internal void RecordLeftOutValue(string key) =>
        Add(new LogEntry(DateTime.Now, LogLevel.Warn,
            Clip($"Saved key '{key.ReplaceLineEndings(" ")}' can't be filtered safely and was left out of the settings file. The other settings are saved.")), notify: false);

    internal void RecordShutdownFailure(string text) =>
        Add(new LogEntry(DateTime.Now, LogLevel.Error, Clip(text)), notify: false);

    private void Add(LogEntry entry, bool notify = true)
    {
        lock (_gate)
        {
            var bytes = Bytes(entry);
            while (_count == _ring.Length || _ringBytes + bytes > MemoryByteLimit)
            {
                var oldest = (_next - _count + _ring.Length) % _ring.Length;
                _ringBytes -= Bytes(_ring[oldest]);
                _ring[oldest] = null!;
                _count--;
            }
            _ring[_next] = entry;
            _next = (_next + 1) % _ring.Length;
            _count++;
            _ringBytes += bytes;
            if (_file is { } file) EnqueueFile(file, entry, bytes);
        }

        if (!notify) return;
        foreach (var listener in Delegate.EnumerateInvocationList(Written))
        {
            try { listener(entry); }
            catch (Exception) { /* Reporting here would call the same listener again. */ }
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
        lock (_gate)
        {
            Array.Clear(_ring);
            (_next, _count, _ringBytes) = (0, 0, 0);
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
}
