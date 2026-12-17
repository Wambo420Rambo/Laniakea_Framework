namespace Laniakea.Persistence;

// The final save attempt and release of the app's settings writer.
internal sealed partial class SettingsFile
{
    /// <summary>Waits for background writes to finish (for tests and close).</summary>
    internal bool WaitForWrites() => _writer.Flush(CloseWait);

    /// <summary>End disk ownership before this app hands its path to another lifetime.</summary>
    internal string? Retire()
    {
        _retired = true;
        if (!_writer.Retire()) return null;

        _pendingSave = null;
        return _problem = $"Closed before finishing the save of {System.IO.Path.GetFileName(Path)}. Pending changes were not written. " +
            "Resolve the storage problem before reopening and reapplying those changes.";
    }

    /// <summary>On close: waits for a write in progress, then saves anything still waiting, on this thread.</summary>
    public void Flush()
    {
        if (_readOnly || _retired) return;
        var finished = _writer.Flush(CloseWait);
        // Stop can skip the frame that would report edits, and Closing can edit too.
        if (Values.TakeChanged()) MarkChanged(Environment.TickCount64);
        if (_changedAt is not null || _writer.TakeFailure() is not null)
            Save();
        else if (!finished)
        {
            _pendingSave = null;
            _problem = "The final save did not finish in time.";
        }
    }
}
