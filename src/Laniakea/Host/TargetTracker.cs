using Laniakea.Rendering;

namespace Laniakea.Host;

/// <summary>What <see cref="TargetTracker"/> asks Windows. Faked in the tests.</summary>
internal interface IWindowSource
{
    /// <summary>
    /// The main window of a process named <paramref name="name"/> (no ".exe") or with id <paramref name="processId"/>,
    /// only of class <paramref name="windowClass"/> when it is set, or zero.
    /// </summary>
    IntPtr Find(string? name, int processId, string? windowClass);

    /// <summary>
    /// The window's client area in screen pixels; false once the window is gone.
    /// Set <paramref name="minimized"/> while a live window is minimized or hidden.
    /// </summary>
    bool TryGetClientArea(IntPtr window, out Rect area, out bool minimized);

    /// <summary>The window in front (the one getting the keyboard), or zero.</summary>
    IntPtr Foreground();

    /// <summary>The id of the process that owns <paramref name="window"/>.</summary>
    int ProcessOf(IntPtr window);

    /// <summary>Brings <paramref name="window"/> to the front.</summary>
    void Activate(IntPtr window);
}

/// <summary>
/// Finds and follows <see cref="LaniakeaOptions.Target"/>: where its client area
/// is, whether it is minimized, and whether it (or Laniakea UI) is in front.
/// An existing window's position and focus are checked every frame.
/// Searching for a missing target is throttled.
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

    /// <summary>True while the target is minimized.</summary>
    public bool Minimized { get; private set; }

    /// <summary>The target's client area (the game's picture, no title bar) in screen pixels.</summary>
    public Rect Area { get; private set; }

    /// <summary>True when there is something to draw over: found, not minimized, not zero-sized.</summary>
    public bool Showing => Found && !Minimized && Area.W > 0 && Area.H > 0;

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
        }
        else if (_lastLookup == long.MinValue || now - _lastLookup >= _pollMilliseconds)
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
            EverFound = true;
            if (!wasFound) Appeared?.Invoke();
            return;
        }

        Window = IntPtr.Zero;
        Minimized = false;
        Area = default;
        if (wasFound) Lost?.Invoke();
    }

    private bool Read(IntPtr window)
    {
        if (!_source.TryGetClientArea(window, out var area, out var minimized)) return false;
        Minimized = minimized;
        if (!minimized) Area = area;
        return true;
    }
}
