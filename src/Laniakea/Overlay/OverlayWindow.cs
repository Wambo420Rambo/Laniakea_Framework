// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md.
using System.Runtime.InteropServices;
using Laniakea.Rendering;
using static Laniakea.Overlay.Native;

namespace Laniakea.Overlay;

/// <summary>
/// A borderless, top-most window covering the main screen, or the target
/// game's picture when one is set. DWM shows only what is drawn on it; clicks
/// go through it (and it never takes the keyboard) unless the menu wants the mouse.
/// </summary>
internal sealed partial class OverlayWindow : IDisposable
{
    private readonly WindowProc _proc; // kept alive: Windows calls it for as long as the class exists
    private readonly IntPtr _instance;
    private int _clickableStyle;
    private bool _clickable = true;
    private bool _shown;
    private bool _nativeDialogOpen;
    private uint PlacementFlags => SWP_NOACTIVATE | (_nativeDialogOpen ? SWP_NOZORDER : 0u);
    internal bool NativeDialogOpen => _nativeDialogOpen;
    private Rect _placed;

    /// <param name="taskbar">True: a taskbar button and an Alt+Tab entry (<see cref="LaniakeaOptions.ShowInTaskbar"/>); false: a tool window with neither.</param>
    /// <param name="composition">True for a flip-model composition swap chain: the window gets no redirection bitmap (DirectComposition draws it).</param>
    public OverlayWindow(string title, string? classPrefix = null, bool taskbar = false, bool composition = false)
    {
        _proc = Proc;
        _instance = GetModuleHandle(null);
        // A class name per process and window: no title, no process id, no brand.
        ClassName = (string.IsNullOrWhiteSpace(classPrefix) ? "wnd" : classPrefix.Trim()) + "." + Guid.NewGuid().ToString("N");
        var className = Marshal.StringToHGlobalUni(ClassName); // Windows copies it while registering
        try
        {
            var windowClass = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(),
                Style = CS_HREDRAW | CS_VREDRAW,
                Proc = Marshal.GetFunctionPointerForDelegate(_proc),
                Instance = _instance,
                Cursor = LoadCursor(IntPtr.Zero, 32512),
                ClassName = className,
            };
            if (RegisterClassExW(ref windowClass) == 0)
                throw new InvalidOperationException($"Couldn't register the overlay window class (error {Marshal.GetLastPInvokeError()}).");
        }
        finally
        {
            Marshal.FreeHGlobal(className);
        }

        Width = GetSystemMetrics(SM_CXSCREEN);
        Height = GetSystemMetrics(SM_CYSCREEN);
        Screen = new Rect(0, 0, Width, Height);
        _placed = Screen;
        Handle = CreateWindowExW(WS_EX_TOPMOST | (taskbar ? WS_EX_APPWINDOW : WS_EX_TOOLWINDOW) | (composition ? WS_EX_NOREDIRECTIONBITMAP : 0), ClassName, title, WS_POPUP, 0, 0, Width, Height,
            IntPtr.Zero, IntPtr.Zero, _instance, IntPtr.Zero);
        if (Handle == IntPtr.Zero)
        {
            var error = Marshal.GetLastPInvokeError();
            UnregisterClassW(ClassName, _instance);
            throw new InvalidOperationException($"Couldn't create the overlay window (error {error}).");
        }
    }

    public IntPtr Handle { get; private set; }

    /// <summary>The window's class name (unique to this window).</summary>
    public string ClassName { get; }

    /// <summary>The main screen, where the window starts.</summary>
    public Rect Screen { get; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <summary>Set before <see cref="Show"/>: gets every message first.</summary>
    public InputHandler? Input { get; set; }

    /// <summary>Raised when the window's client area changes size.</summary>
    public event Action<int, int>? Resized;

    /// <summary>Raised when Windows destroys the window (for example Alt+F4).</summary>
    public event Action? Destroyed;

    /// <summary>An error inside the window procedure (input, a resize handler); reported, never thrown back to Windows.</summary>
    public Action<Exception>? Faulted { get; set; }

    /// <summary>Shows the window and makes it see-through (DWM draws only what we draw).</summary>
    public void Show(bool activate = true)
    {
        if (activate) CaptureForeground();
        ShowWindow(Handle, activate ? SW_SHOW : SW_SHOWNOACTIVATE);
        _shown = true;
        _clickableStyle = GetWindowLong(Handle, GWL_EXSTYLE) & ~WS_EX_TOPMOST;
        DwmExtendFrameIntoClientArea(Handle, new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 });
        _clickable = true;
        SetClickable(false);
    }

    /// <summary>True while the window follows a target: Windows' DPI suggestions are ignored.</summary>
    public bool Following { get; set; }

    /// <summary>Covers <paramref name="area"/> (screen pixels) and shows the window, without taking the keyboard.</summary>
    public void Place(Rect area)
    {
        if (Handle == IntPtr.Zero) return;
        if (area != _placed)
        {
            _placed = area;
            SetWindowPos(Handle, HWND_TOPMOST, (int)area.X, (int)area.Y, (int)area.W, (int)area.H, PlacementFlags);
        }

        if (_shown) return;
        ShowWindow(Handle, SW_SHOWNOACTIVATE);
        _shown = true;
    }

    /// <summary>Hides the window (the target is minimized or gone).</summary>
    public void Hide()
    {
        if (!_shown || Handle == IntPtr.Zero) return;
        RestoreFocus(); // while the window still has the keyboard to give back
        ShowWindow(Handle, SW_HIDE);
        _shown = false;
    }

    /// <summary>Keep the overlay visible behind the picker, without intercepting its input.</summary>
    internal void SetNativeDialogOpen(bool open)
    {
        if (open == _nativeDialogOpen || Handle == IntPtr.Zero) return;
        _nativeDialogOpen = open;
        if (open)
        {
            Input?.SuspendForDialog();
            SetClickable(false);
        }

        // Do not activate either on demotion or restoration. The dialog owns
        // foreground while open; afterward the user can choose what to focus.
        SetWindowPos(Handle, open ? HWND_NOTOPMOST : HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    /// <summary>Takes clicks (the menu wants the mouse) or lets them through to whatever is below.</summary>
    public void SetClickable(bool clickable)
    {
        clickable &= !_nativeDialogOpen;
        if (clickable == _clickable || Handle == IntPtr.Zero) return;
        if (clickable) CaptureForeground(); // the next click may activate this window
        var topmost = GetWindowLong(Handle, GWL_EXSTYLE) & WS_EX_TOPMOST;
        _ = SetWindowLong(Handle, GWL_EXSTYLE, StyleFor(_clickableStyle | topmost, clickable));
        _clickable = clickable;
    }

    /// <summary>
    /// Click-through also means "never activate": the game keeps the keyboard. Once the
    /// menu wants the mouse the window may activate, so it gets WM_CHAR and text boxes work.
    /// </summary>
    internal static int StyleFor(int clickableStyle, bool clickable) =>
        clickable ? clickableStyle : clickableStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;

    /// <summary>Handles every waiting message (not just one, so input never lags behind).</summary>
    public void PumpMessages()
    {
        while (PeekMessageW(out var message, IntPtr.Zero, 0, 0, PM_REMOVE))
        {
            TranslateMessage(message);
            DispatchMessageW(message);
        }
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            RestoreFocus();
            var handle = Handle;
            Handle = IntPtr.Zero;
            DestroyWindow(handle);
        }

        UnregisterClassW(ClassName, _instance);
    }
}
