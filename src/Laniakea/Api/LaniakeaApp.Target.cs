using Laniakea.Host;

namespace Laniakea;

// The target game window's events.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Raised on the menu's thread when <see cref="LaniakeaOptions.Target"/>'s
    /// window appears: at start if the game is already running, or once it
    /// starts. A game that only recreates its window (a new resolution) raises nothing.
    /// </summary>
    public event Action? TargetFound;

    /// <summary>
    /// Raised on the menu's thread when the target's window goes away (the game
    /// closed or crashed). The menu then closes, unless
    /// <see cref="LaniakeaOptions.CloseWhenTargetExits"/> is false: then it keeps
    /// running and finds the game again if it restarts.
    /// </summary>
    public event Action? TargetLost;

    /// <summary>
    /// Raised on the menu's thread when a game goes into exclusive fullscreen
    /// (true) and when it leaves it (false). Windows draws no other window
    /// over exclusive fullscreen, so Laniakea UI's overlay can't be seen then; a
    /// notification asks the user to switch the game to borderless or windowed,
    /// and the log says so too. Use it to tell the user your own way (through
    /// the bridge, say). With a target, only while the target is in front.
    /// Only for Laniakea UI's own overlay: with <see cref="Attach"/> your program draws.
    /// </summary>
    public event Action<bool>? ExclusiveFullscreen;

    // The runtime's events, raised as this app's.
    private void Wire(MenuRuntime runtime)
    {
        runtime.VisibilityChanged += visible => RaiseEach(visible ? "Shown handler" : "Hidden handler", visible ? Shown : Hidden);
        WireAware(runtime); // before RaiseFrame: ILaniakeaAware objects get the app before your Frame handlers run
        runtime.FrameStarted += RaiseFrame;
        runtime.SettingsProblem += (problem, isLoadProblem) =>
        {
            Log.Error(problem);
            var logHint = _options.LogPage ? "See Settings > Log."
                : _options.LogFile is not null ? "See your configured log file." : null;
            var notice = Builtin.LogPage.StorageProblemNotice(_file, isLoadProblem, logHint);
            Notifications.Show(runtime.Context.Notices, notice, NoticeKind.Error);
        };
        runtime.TargetFound += () => RaiseEach("TargetFound handler", TargetFound);
        runtime.TargetLost += () => RaiseEach("TargetLost handler", TargetLost);
        runtime.ExclusiveFullscreenChanged += active =>
        {
            if (active) Log.Warn("The game is in exclusive fullscreen: the overlay can't show over it. Use borderless or windowed.");
            RaiseEach("ExclusiveFullscreen handler", ExclusiveFullscreen, active);
        };
    }
}
