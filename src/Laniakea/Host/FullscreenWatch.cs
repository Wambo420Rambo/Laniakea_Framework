using System.Runtime.InteropServices;

namespace Laniakea.Host;

/// <summary>
/// Notices a game in exclusive fullscreen. Windows shows no other window over
/// such a game, so Laniakea UI's overlay can't be seen there; the user has to switch
/// the game to borderless or windowed. Windows is asked once a second.
/// </summary>
internal sealed partial class FullscreenWatch(Func<bool> probe, int pollMilliseconds = 1000)
{
    private long _lastPoll = long.MinValue;

    /// <summary>True while a program runs in exclusive fullscreen (and, with a target, the target is in front).</summary>
    public bool Active { get; private set; }

    /// <summary>Raised when <see cref="Active"/> changes.</summary>
    public event Action<bool>? Changed;

    /// <summary>Once a frame; <paramref name="relevant"/> is false while the fullscreen program can't be the game.</summary>
    public void Update(long now, bool relevant)
    {
        if (now - _lastPoll < pollMilliseconds && _lastPoll != long.MinValue) return;
        _lastPoll = now;
        bool active;
        try
        {
            active = relevant && probe();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            active = false;
        }

        if (active == Active) return;
        Active = active;
        Changed?.Invoke(active);
    }

    /// <summary>Windows' own answer: <c>SHQueryUserNotificationState</c> says a Direct3D exclusive fullscreen program runs.</summary>
    public static bool WindowsSaysFullscreen() =>
        OperatingSystem.IsWindows() && SHQueryUserNotificationState(out var state) == 0 && state == QUNS_RUNNING_D3D_FULL_SCREEN;

    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
