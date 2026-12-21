namespace Laniakea;

// A consistent copy of the settings for any thread.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>True when the settings class has the public parameterless constructor <see cref="Snapshot"/> needs.</summary>
    public bool CanSnapshot => Setup.Changes.CanSnapshot;

    /// <summary>
    /// A copy of every setting in the menu, taken between frames, so the values
    /// belong together. Safe from any thread; the same copy comes back until
    /// something changes. Needs a public parameterless constructor on the settings class.
    /// Treat it as read-only: it is shared, so writing to it changes what every
    /// later caller gets. Use <see cref="Set"/> to change settings.
    /// <para>It never waits for your code: while the app starts and loads its file, other
    /// threads get the copy from before the start; before the start, while a <see cref="Set"/>
    /// runs your change, they get the copy from before that change. Only if there is no copy
    /// at all (the first one failed) does it wait for that change, at most 2 s.</para>
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings class has no public parameterless constructor,
    /// or there is no copy yet and a <see cref="Set"/> on another thread kept the settings for over 2 s.</exception>
    public TSettings Snapshot()
    {
        // Running (starting included): only the menu thread makes copies; the first one
        // exists since Create, so no thread ever copies while the settings load.
        if (IsRunning) return (TSettings)Setup.Changes.Snapshot();
        // Not running: a fresh copy under LateGate. A Set running your code holds it, and that
        // code may wait for this thread, so then the last copy is returned instead of waiting.
        if (!Monitor.TryEnter(_life.LateGate))
        {
            if (Setup.Changes.HasSnapshot) return (TSettings)Setup.Changes.Snapshot();
            // No copy yet (the first one failed at Create): wait a little for the Set, never forever.
            if (!Monitor.TryEnter(_life.LateGate, SnapshotWaitMilliseconds))
                throw new InvalidOperationException(
                    "Snapshot() has no copy to return while a Set from another thread is running your change, " +
                    "and waiting longer could deadlock. Call it again after that change.");
        }
        try
        {
            if (!IsRunning) Setup.Changes.RefreshSnapshot();
            return (TSettings)Setup.Changes.Snapshot();
        }
        finally
        {
            Monitor.Exit(_life.LateGate);
        }
    }

    // The first copy, made at Create on the creating thread, so a Snapshot() during the start
    // (or during a Set before it) has one to return without waiting.
    private void TakeFirstSnapshot()
    {
        if (!Setup.Changes.CanSnapshot) return;
        try
        {
            Setup.Changes.TakeProvisionalSnapshot();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // The settings class's constructor or a control's copy failed: Snapshot() reports it when called.
        }
    }

    object ILaniakeaApp.Snapshot() => Snapshot();

    /// <summary>How long <see cref="Snapshot"/> waits for a running <see cref="Set"/> when it has no copy yet.</summary>
    internal const int SnapshotWaitMilliseconds = 2000;
}
