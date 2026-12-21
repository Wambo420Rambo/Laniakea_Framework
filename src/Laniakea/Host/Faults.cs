namespace Laniakea.Host;

/// <summary>
/// Errors in the developer's own code (OnDraw, event handlers, a custom
/// control, a panel or page body, a <c>menu.Set</c> change) don't close the
/// app: each is written to <c>error.log</c> with its stack trace, sent
/// to the app's log, and shown as a red notification (once every few seconds
/// per place, so an error that repeats every frame doesn't flood the screen).
/// The menu goes on with the next frame.
/// </summary>
internal static class Faults
{
    /// <summary>The same place shows its error at most this often.</summary>
    public const long NoticeEveryMilliseconds = 5000;

    /// <summary>One app's error bookkeeping (kept in its <see cref="LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public readonly object Gate = new();
        public readonly Dictionary<string, long> LastShown = [];
        public int Count;

        /// <summary>The app's log (<c>menu.Log.Error</c>), set by the app.</summary>
        public Action<string, Exception>? Logged;

        /// <summary>The app's log for a warning that isn't an error (<c>menu.Log.Warn</c>), set by the app.</summary>
        public Action<string>? Warned;

        /// <summary>1 once the switch to software rendering was reported (once per app: not again after a device recovery).</summary>
        public int SoftwareRenderingReported;

        /// <summary>The app's error file and <c>ErrorReported</c> event; null outside an app (tests).</summary>
        public ErrorSink? Errors;

        /// <summary>The app's notifications, set with the context (so closing can still show one).</summary>
        public Notifications.State? Notices;
    }

    /// <summary>
    /// Runs a panel's or page's body; an error is reported as "<paramref name="kind"/> "<paramref name="name"/>""
    /// and the clips it left open are closed. Allocates nothing unless it throws.
    /// </summary>
    public static void Body(Rendering.Painter painter, Action<Ui> body, Ui ui, string kind, string name)
    {
        var clips = painter.ClipDepth;
        try
        {
            body(ui);
        }
        catch (Exception error)
        {
            Report($"{kind} \"{name}\"", error);
        }
        finally
        {
            // The body may have left a clip open, also when it returned normally.
            painter.PopClipsTo(clips);
        }
    }

    /// <summary>Reports an error from <paramref name="where"/> ("OnDraw", "Panel Radar") in the current app.</summary>
    public static void Report(string where, Exception error) => Report(LaniakeaContext.Current.Faults, where, error);

    public static void Report(State state, string where, Exception error)
    {
        bool show;
        lock (state.Gate)
        {
            state.Count++;
            var now = Environment.TickCount64;
            show = !state.LastShown.TryGetValue(where, out var last) || now - last >= NoticeEveryMilliseconds;
            if (show) state.LastShown[where] = now;
        }

        // The file and ErrorReported get the first of each burst, not 60 a second.
        if (show && state.Errors is { } errors) errors.Recovered(where, error);
        else if (show) ErrorReport.TryWriteLog(Path.Combine(LaniakeaContext.Current.FallbackFolder, ErrorReport.FileName), error);
        try
        {
            state.Logged?.Invoke(where, error);
        }
        catch (Exception)
        {
            // A broken log handler must not turn a reported error into a crash.
        }

        if (show) Notifications.Show(state.Notices ?? LaniakeaContext.Current.Notices, $"{where} failed: {error.GetType().Name}: {error.Message}", NoticeKind.Error);
    }
}
