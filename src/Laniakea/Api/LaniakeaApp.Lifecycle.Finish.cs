using Laniakea.Host;

namespace Laniakea;

// The last work of a closing app: handlers, queued changes, files and logs.
public sealed partial class LaniakeaApp<TSettings>
{
    private void WaitForShutdownLogs(Task<LaniakeaError> report)
    {
        var budget = TimeSpan.FromMilliseconds(500);
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            Log.Flush(budget);
            var remaining = budget - System.Diagnostics.Stopwatch.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero) report.Wait(remaining);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Diagnostics may fail; the recorded outcome and exit code still survive.
        }
    }

    private void Finish()
    {
        lock (_bridgeGate) _closing = true;
        RaiseEach("Closing handler", Closing);
        // A Set from Closing (or just before, or from a thread a queued change
        // waits for) is kept. A Set that arrives after the drain waits for this
        // lock, then applies and saves on its own thread. No user code runs
        // while this lock is held, so nothing here can wait for that Set.
        _life.Drain(error => Faults.Report(Setup.Context.Faults, "A change from your code", error));
        lock (_life.LateGate)
        {
            try
            {
                _file.Flush();
            }
            catch (Exception error)
            {
                Error ??= error;
            }
        }

        // An attached host can close before the first frame reports a load error.
        if (_file.TakeLoadProblem() is { } load) Log.RecordShutdownFailure(load);
        if (Error is not null) _errors.Fatal(Error, ErrorReport.CrashText(Error));

        try
        {
            // The last line written by a Closing handler (or by Set work above)
            // must be in the file before the owner's OnClose looks at it.
            Log.Flush(TimeSpan.FromSeconds(2));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A log that can't be written must not stop the app from closing.
        }

        try
        {
            _options.OnClose?.Invoke();
        }
        catch (Exception error)
        {
            _errors.Fatal(error, ErrorReport.CrashText(error));
            Error ??= error;
        }

        Setup.Context.Sound.Close(); // retire this player; wait at most a second for its worker
        string? retiredSave;
        lock (_life.LateGate)
        {
            // Complete any late save that won the gate. Retire this writer
            // before releasing the process/title claims to its successor.
            retiredSave = _file.Retire();
        }

        Task<LaniakeaError>? report = null;
        if (retiredSave is { } finalSaveFailure)
        {
            var failure = new IOException(finalSaveFailure);
            Error ??= failure; // Standalone Run must return a nonzero exit code.
            Log.RecordShutdownFailure(finalSaveFailure);
            report = _errors.PrepareShutdownReport("Saving settings at shutdown", failure);
            // Give both file logs one shared, bounded budget. No dialogs or user
            // callbacks run here, including when a configured log cannot be written.
            WaitForShutdownLogs(report);
        }

        Setup.Context.ReleaseCurrent();
        _life.Close();
        if (report is not null) _ = _errors.ReportAfterClose(report);
    }
}
