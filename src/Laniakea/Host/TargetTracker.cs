using Laniakea.Rendering;

namespace Laniakea.Host;

internal enum WindowVisibility { Visible, Minimized, Hidden }

/// <summary>What <see cref="TargetTracker"/> asks Windows. Faked in the tests.</summary>
internal interface IWindowSource
{
    /// <summary>
    /// The main window of a process named <paramref name="name"/> (no ".exe") or with id <paramref name="processId"/>,
    /// only of class <paramref name="windowClass"/> when it is set, or zero.
    /// With <paramref name="showingOnly"/>, skip minimized and zero-size windows.
    /// </summary>
    IntPtr Find(string? name, int processId, string? windowClass, bool showingOnly = false);

    /// <summary>
    /// A live window's visibility and, when visible, its client area in screen pixels.
    /// False once the window is gone or its area can't be read.
    /// </summary>
    bool TryGetClientArea(IntPtr window, out Rect area, out WindowVisibility visibility);

    /// <summary>The window in front (the one getting the keyboard), or zero.</summary>
    IntPtr Foreground();

    /// <summary>The id of the process that owns <paramref name="window"/>.</summary>
    int ProcessOf(IntPtr window);

    /// <summary>Brings <paramref name="window"/> to the front.</summary>
    void Activate(IntPtr window);
}

/// <summary>
/// Finds and follows <see cref="LaniakeaOptions.Target"/>: where its client area
/// is, whether it is visible, and whether it (or Laniakea UI) is in front.
/// An existing window's position and focus are checked every frame.
/// Searching for a missing target or a hidden window's replacement is throttled.
/// </summary>
internal sealed class TargetTracker
{
    private readonly IWindowSource _source;
    private readonly string? _name;
    private readonly int _processId;
    private readonly IntPtr _fixedWindow;
    private readonly string? _windowClass;
    private readonly int _pollMilliseconds;
    private readonly bool _keysOnlyInFront;
    private readonly int _ownProcess = Environment.ProcessId;
    private long _lastLookup = long.MinValue;
    private WindowVisibility _visibility;
    private int _windowProcessId; // the selected window's actual owner; zero for a fixed HWND

    /// <param name="processId">A process to follow instead of the options' target (a bridged game).</param>
    public TargetTracker(LaniakeaOptions options, IWindowSource source, int processId = 0)
    {
        Required = processId <= 0;
        _source = source;
        _name = processId > 0 ? null : options.TargetName;
        _processId = processId > 0 ? processId : options.TargetProcessId;
        _fixedWindow = options.TargetWindow;
        _windowClass = string.IsNullOrWhiteSpace(options.TargetWindowClass) ? null : options.TargetWindowClass.Trim();
        _pollMilliseconds = options.TargetPollMilliseconds;
        _keysOnlyInFront = options.KeysOnlyWhenTargetFocused;
    }

    /// <summary>
    /// True for <see cref="LaniakeaOptions.Target"/>: nothing is drawn until the game is found.
    /// False for a bridged game's process: until its window is found the overlay
    /// covers the screen as if there were no target (the game may have no window at all).
    /// </summary>
    public bool Required { get; }

    /// <summary>True once the target's window has been found.</summary>
    public bool EverFound { get; private set; }

    /// <summary>True while the overlay should act as if there were no target (an optional target not found yet).</summary>
    public bool Standby => !Required && !EverFound;

    /// <summary>The target's window, or zero while it isn't running.</summary>
    public IntPtr Window { get; private set; }

    /// <summary>True while the target's window exists.</summary>
    public bool Found => Window != IntPtr.Zero;

    /// <summary>The target's client area (the game's picture, no title bar) in screen pixels.</summary>
    public Rect Area { get; private set; }

    /// <summary>True when there is something to draw over: found, visible and not zero-sized.</summary>
    public bool Showing => Found && _visibility == WindowVisibility.Visible && Area.W > 0 && Area.H > 0;

    /// <summary>True when the target or one of this program's windows (the overlay) is in front.</summary>
    public bool InFront { get; private set; }

    /// <summary>Whether the menu key, binds and hotkeys may fire now.</summary>
    public bool KeysAllowed => !_keysOnlyInFront || InFront || Standby;

    /// <summary>Raised when the target's window appears (the first time, or after it was lost).</summary>
    public event Action? Appeared;

    /// <summary>Raised when the target's window goes away (the game closed).</summary>
    public event Action? Lost;

    /// <summary>Refreshes an existing window before positioning the overlay.</summary>
    public void Update(long now)
    {
        if (Found)
        {
            // Moving and resizing are independent of target discovery. The usual
            // case is one cheap read of a known HWND, not a window enumeration.
            if (!Read(Window)) Lookup(now);
            else if (_windowProcessId > 0 && LookupDue(now))
            {
                // After the game closed, Windows can give its window handle to another program:
                // checked on the lookup interval, as a handle that is read fine every frame.
                _lastLookup = now;
                var owner = _source.ProcessOf(Window);
                if (owner > 0 && owner != _windowProcessId) Lookup(now);
                else if (_visibility == WindowVisibility.Hidden) FollowReplacement(now);
            }
        }
        else if (LookupDue(now))
        {
            Lookup(now);
        }

        var front = _source.Foreground();
        InFront = front != IntPtr.Zero && (front == Window || _source.ProcessOf(front) == _ownProcess);
    }

    /// <summary>Gives the keyboard back to the target, if Laniakea UI has it (called when the menu closes).</summary>
    public void ReturnFocus()
    {
        if (!Found) return;
        var front = _source.Foreground();
        if (front != Window && front != IntPtr.Zero && _source.ProcessOf(front) == _ownProcess)
            _source.Activate(Window);
    }

    private bool LookupDue(long now) => _lastLookup == long.MinValue || now - _lastLookup >= _pollMilliseconds;

    // Some programs hide a window and keep it alive after showing its replacement.
    // Stay with that process and window class; a hidden target alone isn't a loss.
    private void FollowReplacement(long now)
    {
        _lastLookup = now;
        var replacement = _source.Find(null, _windowProcessId, _windowClass, showingOnly: true);
        if (replacement != IntPtr.Zero && Read(replacement, mustBeShowing: true))
            Window = replacement;
    }

    private void Lookup(long now)
    {
        _lastLookup = now;
        var wasFound = Found;

        // A game that recreates its window (e.g. on resolution change) is
        // found again in the same update, with no Lost/Appeared.
        var window = _fixedWindow != IntPtr.Zero ? _fixedWindow : _source.Find(_name, _processId, _windowClass);
        if (window != IntPtr.Zero && Read(window))
        {
            Window = window;
            _windowProcessId = _fixedWindow == IntPtr.Zero ? _source.ProcessOf(window) : 0;
            EverFound = true;
            if (!wasFound) Appeared?.Invoke();
            return;
        }

        Window = IntPtr.Zero;
        _windowProcessId = 0;
        Area = default;
        if (wasFound) Lost?.Invoke();
    }

    private bool Read(IntPtr window, bool mustBeShowing = false)
    {
        if (!_source.TryGetClientArea(window, out var area, out var visibility)) return false;
        if (mustBeShowing && (visibility != WindowVisibility.Visible || area.W <= 0 || area.H <= 0))
            return false;
        _visibility = visibility;
        if (visibility == WindowVisibility.Visible) Area = area;
        return true;
    }
}
