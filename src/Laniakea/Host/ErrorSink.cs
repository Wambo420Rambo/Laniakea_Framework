namespace Laniakea.Host;

/// <summary>
/// Where one app's errors go: <c>error.log</c>, the app's
/// <c>ErrorReported</c> event, and (for errors that close the menu, where
/// <see cref="ErrorDialog"/> allows) a message box.
/// </summary>
internal sealed class ErrorSink(string title, Func<string?> logPath, ErrorDialog dialog,
    string? fallbackFolder = null, string dialogsVariable = ErrorReport.DialogsVariable)
{
    private string? _path;
    private bool _resolved;

    /// <summary>The app's <c>ErrorReported</c> event.</summary>
    public Action<LaniakeaError>? Reported { get; set; }

    /// <summary>True while the menu runs inside the host's program (<c>Attach</c>): <see cref="ErrorDialog.Auto"/> shows no box then.</summary>
    public bool Attached { get; set; }

    /// <summary>True when an error that closes the menu shows a message box.</summary>
    public bool ShowsDialog => ErrorReport.DialogsAllowedFor(dialogsVariable) && Wants(dialog, Attached);

    /// <summary>The rule of <see cref="ErrorDialog"/>, apart from the platform and the dialogs variable.</summary>
    internal static bool Wants(ErrorDialog dialog, bool attached) => dialog switch
    {
        ErrorDialog.Always => true,
        ErrorDialog.Never => false,
        _ => !attached,
    };

    /// <summary>An error that closed the menu (or stopped it from starting).</summary>
    public void Fatal(Exception error, string message)
    {
        var log = ErrorReport.TryWriteLog(LogPath(), error, fallbackFolder);
        var shown = log is null ? message : message + $"\n\nDetails: {log}";
        Console.Error.WriteLine(shown);
        Raise(new LaniakeaError(error, message, null, fatal: true, log));
        if (ShowsDialog) ErrorReport.ShowDialog(title, shown);
    }

    /// <summary>An error in the developer's code that the menu survived (already throttled by the caller).</summary>
    public void Recovered(string where, Exception error)
    {
        Raise(PrepareRecovered(where, error));
    }

    private LaniakeaError PrepareRecovered(string where, Exception error)
    {
        var log = ErrorReport.TryWriteLog(LogPath(), error, fallbackFolder);
        return new LaniakeaError(error, $"{where} failed: {error.GetType().Name}: {error.Message}", where, fatal: false, log);
    }

    // Only the file write is given a bounded head start before Closed.
    internal Task<LaniakeaError> PrepareShutdownReport(string where, Exception error) =>
        Task.Run(() => PrepareRecovered(where, error));

    internal Task ReportAfterClose(Task<LaniakeaError> prepared) =>
        Task.Run(async () => Raise(await prepared.ConfigureAwait(false)));

    private void Raise(LaniakeaError report)
    {
        if (Reported is not { } handlers) return;
        foreach (var handler in handlers.GetInvocationList().Cast<Action<LaniakeaError>>())
        {
            try
            {
                handler(report);
            }
            catch (Exception error)
            {
                // A broken handler must not hide the error it was told about.
                ErrorReport.TryWriteLog(LogPath(), error, fallbackFolder);
            }
        }
    }

    // Resolved on first use: building an app writes nothing to disk (it might never fail).
    private string? LogPath()
    {
        if (_resolved) return _path;
        try
        {
            _path = logPath();
        }
        catch (Exception)
        {
            _path = null;
        }

        _resolved = true;
        return _path;
    }
}
