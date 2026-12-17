namespace Laniakea.Host;

/// <summary>Where an app is in its life. <see cref="LifeTransitions"/> lists every move between them.</summary>
internal enum LifeState
{
    Created,
    Running,
    RunningAttached,
    Closed,
}

/// <summary>
/// The moves an <see cref="AppLifecycle"/> may make, and nothing else: a move that
/// isn't listed throws, so a race that would bring a closed app back to life fails
/// loudly instead of running it twice.
/// </summary>
internal static class LifeTransitions
{
    /// <summary>Every allowed move, with the call that makes it.</summary>
    public static readonly (LifeState From, LifeState To, string By)[] Allowed =
    [
        (LifeState.Created, LifeState.Running, "Begin"),
        (LifeState.Created, LifeState.RunningAttached, "Begin"),
        (LifeState.Running, LifeState.Created, "Abandon"),
        (LifeState.RunningAttached, LifeState.Created, "Abandon"),
        (LifeState.Created, LifeState.Closed, "TryCloseBeforeStart"),
        (LifeState.Running, LifeState.Closed, "Close"),
        (LifeState.RunningAttached, LifeState.Closed, "Close"),
        (LifeState.Closed, LifeState.Closed, "Close"), // after TryCloseBeforeStart
    ];

    /// <summary>True when some call may move the app from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool IsAllowed(LifeState from, LifeState to)
    {
        foreach (var (f, t, _) in Allowed)
            if (f == from && t == to) return true;
        return false;
    }

    /// <summary>True when the call <paramref name="by"/> may make that move.</summary>
    public static bool IsAllowed(LifeState from, LifeState to, string by)
    {
        foreach (var (f, t, b) in Allowed)
            if (f == from && t == to && b == by) return true;
        return false;
    }
}
