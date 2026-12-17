using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Host;

// The target game window: following it, key gating, focus, events.
internal sealed partial class MenuRuntime
{
    private bool _keysLive = true;
    private bool _targetKeysWereAllowed = true;
    private bool _pickerWasOpen;
    private bool _pickerSuspendsKeys;

    /// <summary>Whether keys reach the menu now (the target or the menu is in front). For tests.</summary>
    internal bool KeysLive => _keysLive;
    private bool _focusHooked;

    /// <summary>The target game window, or null when <see cref="LaniakeaOptions.Target"/> isn't set.</summary>
    public TargetTracker? Target { get; private set; }

    /// <summary>Where the backend's window sits on the screen (Laniakea UI's overlay follows the target; zero otherwise).</summary>
    public Vector2 Origin { get; set; }

    /// <summary>Raised on the render thread when the target's window appears.</summary>
    public event Action? TargetFound;

    /// <summary>Raised on the render thread when the target's window goes away.</summary>
    public event Action? TargetLost;

    private FullscreenWatch? _fullscreen;

    /// <summary>Raised on the render thread when a game enters (true) or leaves (false) exclusive fullscreen.</summary>
    public event Action<bool>? ExclusiveFullscreenChanged;

    /// <summary>Laniakea UI's own overlay asks for this: its window can't show over exclusive fullscreen.</summary>
    public void WatchFullscreen(Func<bool> probe, int pollMilliseconds = 1000)
    {
        _fullscreen = new FullscreenWatch(probe, pollMilliseconds);
        _fullscreen.Changed += active =>
        {
            if (active)
                Notifications.Show("The game runs in exclusive fullscreen, which hides every overlay. Switch it to borderless or windowed.", NoticeKind.Error);
            var handler = ExclusiveFullscreenChanged;
            Guard(handler is null ? null : () => handler(active), "ExclusiveFullscreen handler");
        };
    }

    private void CreateTarget()
    {
        if (_options.HasTarget && Target is null) Follow(0);
    }

    /// <summary>Follows the window of process <paramref name="processId"/> (a bridged game's hello), unless the options name a target.</summary>
    public void FollowProcess(int processId)
    {
        if (!_options.HasTarget && processId > 0) Follow(processId);
    }

    private void Follow(int processId)
    {
        Target = new TargetTracker(_options, _options.WindowSource ?? DefaultWindows(), processId);
        Target.Appeared += () => Guard(TargetFound, "TargetFound handler");
        Target.Lost += () =>
        {
            Guard(TargetLost, "TargetLost handler");
            if (_options.CloseWhenTargetExits && Target is { Required: true }) _backend.Close(); // the game closed: so does the menu
        };
        if (!_focusHooked)
        {
            _focusHooked = true;
            VisibilityChanged += visible =>
            {
                if (!visible) Target?.ReturnFocus(); // closing the menu gives the game its keyboard back
            };
        }

        Target.Update(Environment.TickCount64);
    }

    private static IWindowSource DefaultWindows() =>
        OperatingSystem.IsWindows() ? new Overlay.Win32Windows() : new NoWindows();

    // Once a frame, before any key is read: may the menu key, binds and hotkeys fire?
    private void UpdateTarget()
    {
        _fullscreen?.Update(Environment.TickCount64, Target is null || Target.InFront);
        Target?.Update(Environment.TickCount64);
        var targetKeysAllowed = Target?.KeysAllowed ?? true;
        var pickerOpen = PictureDialog.IsOpen;
        var pickerJustClosed = _pickerWasOpen && !pickerOpen;

        if (pickerJustClosed || (targetKeysAllowed && !_targetKeysWereAllowed && !pickerOpen))
        {
            Input.Keyboard.ForgetTaps();
            Context.BeginKeyFrame();
        }
        // On the first frame back, sample held keys without firing. A key
        // pressed just before the dialog closed is not a new game/menu press.
        _pickerSuspendsKeys = pickerOpen || pickerJustClosed;
        _pickerWasOpen = pickerOpen;
        _targetKeysWereAllowed = targetKeysAllowed;
        _keysLive = targetKeysAllowed && !_pickerSuspendsKeys;
        Context.KeysAllowed = _keysLive; // Hold binds read the key state themselves, from any thread
    }

    // The game's picture in the backend's coordinates; the whole screen without a target.
    private Rect TargetArea()
    {
        if (Target is not { Showing: true } target)
        {
            var size = ImGuiNET.ImGui.GetIO().DisplaySize;
            return new Rect(0, 0, size.X, size.Y);
        }

        var area = target.Area;
        return new Rect(area.X - Origin.X, area.Y - Origin.Y, area.W, area.H);
    }

    /// <summary>Off Windows nothing is ever found.</summary>
    private sealed class NoWindows : IWindowSource
    {
        public IntPtr Find(string? name, int processId, string? windowClass, bool showingOnly = false) => IntPtr.Zero;

        public bool TryGetClientArea(IntPtr window, out Rect area, out WindowVisibility visibility)
        {
            (area, visibility) = (default, default);
            return false;
        }

        public IntPtr Foreground() => IntPtr.Zero;
        public int ProcessOf(IntPtr window) => 0;
        public void Activate(IntPtr window) { }
    }
}
