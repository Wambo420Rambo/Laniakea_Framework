using Laniakea.Host;

namespace Laniakea;

// The last work of a closing app: handlers, queued changes, files and logs.
public sealed partial class LaniakeaApp<TSettings>
{
    private void Finish()
    {
        lock (_bridgeGate) _closing = true;
        RaiseEach("Closing handler", Closing);
        // A Set from Closing (or just before, or from a thread a queued change
        // waits for) is kept. A Set that arrives after the drain waits for this
        // lock, then applies and saves on its own thread. No user code runs
        // while this lock is held, so nothing here can wait for that Set.
        _life.Drain(error => Faults.Report(Setup.Context.Faults, "A change from your code", error));
        string? failure = null;
        lock (_life.LateGate)
        {
            try
            {
                _file.Flush();
                failure = _file.Problem;
            }
            catch (Exception error)
            {
                Error ??= error;
            }
        }

        if (failure is not null) Log.Error(failure);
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
            retiredSave = _file.Retire() ?? _file.Problem;
        }

        // Log handlers are user code; don't run them under LateGate.
        if (retiredSave is not null && retiredSave != failure)
        {
            Log.Error(retiredSave);
            Log.Flush(TimeSpan.FromSeconds(2));
        }
        Setup.Context.ReleaseCurrent();
        _life.Close();
    }
}
