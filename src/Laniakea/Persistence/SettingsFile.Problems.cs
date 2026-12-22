namespace Laniakea.Persistence;

internal sealed partial class SettingsFile
{
    private bool _snapshotFailed;

    // Snapshot failures don't reach the writer. Retry after an edit or at close,
    // not every frame: a value that can't be serialized needs changing first.
    private bool TrySnapshot(out string text)
    {
        try
        {
            text = Text();
            _snapshotFailed = false;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            text = "";
            _snapshotFailed = true;
            _problem = $"Couldn't save {System.IO.Path.GetFileName(Path)}: {error.Message}";
            return false;
        }
    }

    internal bool IsReadOnly => _readOnly;
    internal string? DataDirectoryRoot { get; init; }

    private bool _reportedLoadProblem, _reportedSaveProblem;
    private long _observedSuccessfulWrites;

    internal string? TakeLoadProblem()
    {
        if (_reportedLoadProblem || LoadProblem is not { } problem) return null;
        _reportedLoadProblem = true;
        return problem;
    }

    // The render thread reports each continuous fault once. A successful write
    // clears the save fault so a later recurrence can be reported again.
    internal void ReportProblems(Action<string, bool> report)
    {
        if (TakeLoadProblem() is { } load) report(load, true);

        var writes = _writer.SuccessfulWrites;
        if (writes != _observedSuccessfulWrites)
        {
            _observedSuccessfulWrites = writes;
            _reportedSaveProblem = false;
        }
        if (!_reportedSaveProblem && Problem is { } save)
        {
            _reportedSaveProblem = true;
            report(save, false);
        }
    }

}
