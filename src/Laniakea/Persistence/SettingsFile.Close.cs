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
        StopWatchingUnreadable();
        var abandoned = _writer.Retire();
        if (_readOnly || !AutoSave) return null;
        if (!abandoned) return Problem;

        return _problem = $"Closed before finishing the save of {System.IO.Path.GetFileName(Path)}. Pending changes were not written. " +
            "Resolve the storage problem before reopening and reapplying those changes.";
    }

    /// <summary>On close: waits for a write in progress, then saves anything still waiting, on this thread.</summary>
    public void Flush() => Flush(CloseWait);

    internal void Flush(TimeSpan timeout)
    {
        if (_readOnly || _retired) return;
        // A timeout only means a write may still be in progress. Retire
        // settles whether it published or was abandoned before the rename.
        var settled = _writer.Flush(timeout);
        // Stop can skip the frame that would report edits, and Closing can edit too.
        if (Values.TakeChanged()) MarkChanged(Environment.TickCount64);
        // Retry an old I/O error only when there is no recovery write still pending.
        // A newer edit still needs its own snapshot even if an old write is in flight.
        if (_changedAt is not null || _snapshotFailed || (settled && _writer.Problem is not null))
            Save(timeout);
    }
}
