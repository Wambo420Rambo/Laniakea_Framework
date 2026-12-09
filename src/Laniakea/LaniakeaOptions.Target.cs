using Laniakea.Host;

namespace Laniakea;

// The game window the overlay sits on.
public sealed partial class LaniakeaOptions
{
    /// <summary>
    /// The game the overlay belongs to, by process name: <c>"Bloodshed.exe"</c>
    /// or <c>"Bloodshed"</c>. Null (the default): the overlay covers the main
    /// screen, as before. With a target the overlay sits exactly on the game's
    /// picture (any monitor), moves and resizes with it, draws nothing while
    /// it is minimized or not running, and gives it the keyboard back when the
    /// menu closes. See <see cref="KeysOnlyWhenTargetFocused"/>,
    /// <see cref="LaniakeaApp{TSettings}.TargetFound"/> and <see cref="DrawContext.Target"/>.
    /// Exclusive fullscreen games hide every overlay: use borderless or windowed.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>The target by process id instead of by name (0 = not used).</summary>
    public int TargetProcessId { get; init; }

    /// <summary>The target by window handle instead of by name (zero = not used).</summary>
    public nint TargetWindow { get; init; }

    /// <summary>
    /// The class name of the game's window (Spy++ shows it, for example
    /// <c>"UnityWndClass"</c> or <c>"UnrealWindow"</c>). Null (the default): the
    /// target's largest visible window. Set it when the game has more than one
    /// window and the wrong one is picked.
    /// </summary>
    public string? TargetWindowClass { get; init; }

    /// <summary>
    /// True (the default): with a target set, the menu key, binds, hotkeys and
    /// config keys only work while the game or the menu is in front, so typing
    /// in another program doesn't trigger them. The panic key always works.
    /// No effect without a target.
    /// </summary>
    public bool KeysOnlyWhenTargetFocused { get; init; } = true;

    /// <summary>
    /// True (the default): when the target game closes, the menu closes too
    /// (and saves), and it doesn't wait for the game to start again. False:
    /// the menu keeps running and follows the game when it starts again.
    /// No effect without a target.
    /// </summary>
    public bool CloseWhenTargetExits { get; init; } = true;

    /// <summary>True when one of the target options is set.</summary>
    internal bool HasTarget => TargetName is not null || TargetProcessId > 0 || TargetWindow != 0;

    /// <summary><see cref="Target"/> as Windows names processes: no folder, no ".exe".</summary>
    internal string? TargetName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Target)) return null;
            var name = Target.Trim();
            name = name[(name.LastIndexOfAny(['\\', '/']) + 1)..]; // a full path works too
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        }
    }

    /// <summary>Where the target is looked up (Windows itself unless a test fakes it).</summary>
    internal IWindowSource? WindowSource { get; init; }

    /// <summary>How often Windows is asked where the target is.</summary>
    internal int TargetPollMilliseconds { get; init; } = 250;

    private void ValidateTarget()
    {
        if (TargetProcessId < 0)
            throw new InvalidOperationException($"LaniakeaOptions.TargetProcessId can't be negative ({TargetProcessId}).");
        if (Target is not null && TargetName is null or "")
            throw new InvalidOperationException("LaniakeaOptions.Target needs a process name, for example \"Bloodshed.exe\".");
    }
}
