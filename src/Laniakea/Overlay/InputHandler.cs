// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md.
using ImGuiNET;
using static Laniakea.Overlay.Native;

namespace Laniakea.Overlay;

/// <summary>Turns the overlay window's messages into ImGui input, and ImGui's cursor into the Windows cursor.</summary>
internal sealed class InputHandler(IntPtr window, bool keyboardNavigation = false)
{
    private ImGuiMouseCursor _lastCursor = ImGuiMouseCursor.COUNT;
    private bool _keyboardNavigation = keyboardNavigation;
    private readonly MouseCapture _mouse = new(window, GetCapture, handle => SetCapture(handle), () => ReleaseCapture());

    // Release a key that may already be held before filtering subsequent Tab
    // messages. Otherwise ImGui can keep repeating a Tab whose up event we drop.
    internal void SetKeyboardNavigation(bool enabled, ImGuiIOPtr io)
    {
        if (_keyboardNavigation && !enabled) io.AddKeyEvent(ImGuiKey.Tab, false);
        _keyboardNavigation = enabled;
    }

    // ImGui 1.91 creates Tab focus requests even with NavEnableKeyboard off.
    // Leave all other keys available to editing, search and explicit shortcuts.
    internal static bool ForwardKey(ImGuiKey key, bool keyboardNavigation) =>
        key != ImGuiKey.None && (key != ImGuiKey.Tab || keyboardNavigation);

    /// <summary>Once a frame, before NewFrame. Returns whether ImGui wants the mouse (the window should take clicks).</summary>
    public bool Update()
    {
        var io = ImGui.GetIO();
        if (GetCursorPos(out var point) && ScreenToClient(window, ref point))
            io.AddMousePosEvent(point.X, point.Y);

        var cursor = io.MouseDrawCursor ? ImGuiMouseCursor.None : ImGui.GetMouseCursor();
        if (cursor != _lastCursor)
        {
            _lastCursor = cursor;
            ApplyCursor(io, cursor);
        }

        _mouse.Reconcile(IsMouseButtonDown, io.AddMouseButtonEvent, GetForegroundWindow() == window);
        return _mouse.Active || io.WantCaptureMouse;
    }

    internal void SuspendForDialog()
    {
        var io = ImGui.GetIO();
        _mouse.Cancel(io.AddMouseButtonEvent);
        io.AddFocusEvent(false);
    }

    /// <summary>True if the message was handled and Windows' default handling should be skipped.</summary>
    public bool Handle(uint message, UIntPtr wParam, IntPtr lParam)
    {
        if (ImGui.GetCurrentContext() == IntPtr.Zero) return false;
        var io = ImGui.GetIO();
        switch (message)
        {
            case WM_SETFOCUS:
            case WM_KILLFOCUS:
                io.AddFocusEvent(message == WM_SETFOCUS);
                if (message == WM_KILLFOCUS) _mouse.Cancel(io.AddMouseButtonEvent);
                break;
            case WM_CANCELMODE:
                _mouse.Cancel(io.AddMouseButtonEvent);
                break;
            case WM_CAPTURECHANGED:
                _mouse.Lost(io.AddMouseButtonEvent);
                break;
            case WM_LBUTTONDOWN or WM_LBUTTONDBLCLK or WM_LBUTTONUP:
                _mouse.Button(0, message != WM_LBUTTONUP, io.AddMouseButtonEvent);
                break;
            case WM_RBUTTONDOWN or WM_RBUTTONDBLCLK or WM_RBUTTONUP:
                _mouse.Button(1, message != WM_RBUTTONUP, io.AddMouseButtonEvent);
                break;
            case WM_MBUTTONDOWN or WM_MBUTTONDBLCLK or WM_MBUTTONUP:
                _mouse.Button(2, message != WM_MBUTTONUP, io.AddMouseButtonEvent);
                break;
            case WM_XBUTTONDOWN or WM_XBUTTONDBLCLK or WM_XBUTTONUP:
                _mouse.Button(High((nint)wParam) == 1 ? 3 : 4, message != WM_XBUTTONUP, io.AddMouseButtonEvent);
                break;
            case WM_MOUSEWHEEL:
                io.AddMouseWheelEvent(0f, High((nint)wParam) / 120f);
                break;
            case WM_MOUSEHWHEEL:
                io.AddMouseWheelEvent(-High((nint)wParam) / 120f, 0f);
                break;
            case WM_KEYDOWN or WM_SYSKEYDOWN or WM_KEYUP or WM_SYSKEYUP:
                var down = message is WM_KEYDOWN or WM_SYSKEYDOWN;
                var key = (ulong)wParam < 256 ? KeyMap.Of((int)wParam) : ImGuiKey.None;
                if (ForwardKey(key, _keyboardNavigation))
                {
                    // Windows only reports Print Screen going up.
                    if (key == ImGuiKey.PrintScreen && !down) io.AddKeyEvent(key, true);
                    io.AddKeyEvent(key, down);
                }

                break;
            case WM_CHAR:
                io.AddInputCharacterUTF16((ushort)wParam);
                break;
            case WM_SETCURSOR:
                if (Low(lParam) == 1) // HTCLIENT
                {
                    _lastCursor = io.MouseDrawCursor ? ImGuiMouseCursor.None : ImGui.GetMouseCursor();
                    return ApplyCursor(io, _lastCursor);
                }

                break;
        }

        return false;
    }

    private static bool IsMouseButtonDown(int button)
    {
        // GetAsyncKeyState reports physical left/right; window messages use the
        // logical buttons. Respect the user's swapped-primary-button setting.
        var swapped = button <= 1 && GetSystemMetrics(SM_SWAPBUTTON) != 0;
        var key = button switch
        {
            0 => swapped ? 0x02 : 0x01,
            1 => swapped ? 0x01 : 0x02,
            2 => 0x04,
            3 => 0x05,
            _ => 0x06,
        };
        return (GetAsyncKeyState(key) & 0x8000) != 0;
    }

    private static bool ApplyCursor(ImGuiIOPtr io, ImGuiMouseCursor cursor)
    {
        if ((io.ConfigFlags & ImGuiConfigFlags.NoMouseCursorChange) != 0) return false;
        if (cursor == ImGuiMouseCursor.None)
        {
            SetCursor(IntPtr.Zero);
            return true;
        }

        var id = cursor switch
        {
            ImGuiMouseCursor.TextInput => 32513,
            ImGuiMouseCursor.ResizeAll => 32646,
            ImGuiMouseCursor.ResizeEW => 32644,
            ImGuiMouseCursor.ResizeNS => 32645,
            ImGuiMouseCursor.ResizeNESW => 32643,
            ImGuiMouseCursor.ResizeNWSE => 32642,
            ImGuiMouseCursor.Hand => 32649,
            ImGuiMouseCursor.NotAllowed => 32648,
            _ => 32512, // arrow
        };
        SetCursor(LoadCursor(IntPtr.Zero, id));
        return true;
    }
}
