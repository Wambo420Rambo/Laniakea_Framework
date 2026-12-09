namespace Laniakea;

/// <summary>
/// An error Laniakea UI reported (<see cref="LaniakeaApp{TSettings}.ErrorReported"/>): one that closed
/// the menu, or one in your own code that the menu caught and survived.
/// </summary>
public sealed class LaniakeaError
{
    internal LaniakeaError(Exception exception, string message, string? where, bool fatal, string? logFile)
    {
        Exception = exception;
        Message = message;
        Where = where;
        Fatal = fatal;
        LogFile = logFile;
    }

    /// <summary>The exception.</summary>
    public Exception Exception { get; }

    /// <summary>The text Laniakea UI shows for it (in the message box, or the notification), without the log path.</summary>
    public string Message { get; }

    /// <summary>The place in your code that failed ("OnDraw", "Changed handler", "Panel \"Radar\""), or null for an error that closed the menu.</summary>
    public string? Where { get; }

    /// <summary>True when the error closed the menu; false when the menu caught it and goes on.</summary>
    public bool Fatal { get; }

    /// <summary>The <c>error.log</c> the details were written to, or null when it couldn't be written (or wasn't, see <see cref="LaniakeaApp{TSettings}.ErrorReported"/>).</summary>
    public string? LogFile { get; }

    /// <inheritdoc/>
    public override string ToString() => Message;
}
