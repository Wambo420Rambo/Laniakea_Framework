using System.Runtime.InteropServices;
using Laniakea.Overlay;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// The small Win32 surface the desktop overlay tests need: the foreground
/// window, focusing a known window, finding Laniakea UI's window, window rectangles
/// and posting the input messages a real window receives.
/// </summary>
internal static partial class DesktopProbe
{
    [LibraryImport("user32.dll")]
    internal static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ShowWindow(IntPtr window, int command);

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetWindowRect(IntPtr window, out NativeRect rect);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static partial IntPtr GetWindowLongPtr(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetCursorPos(int x, int y);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point
    {
        public int X, Y;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    internal static partial IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    internal static partial void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

    [LibraryImport("user32.dll", EntryPoint = "mouse_event")]
    internal static partial void mouse_event(uint flags, int x, int y, uint data, UIntPtr extraInfo);

    /// <summary>Clicks the left mouse button for real, at wherever the cursor already is.</summary>
    internal static void Click()
    {
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); // LEFTDOWN
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); // LEFTUP
    }

    /// <summary>Turns the wheel for real: positive is away from you.</summary>
    internal static void Wheel(int notches) =>
        mouse_event(0x0800, 0, 0, unchecked((uint)(notches * 120)), UIntPtr.Zero); // WHEEL

    internal delegate bool EnumWindowsProc(IntPtr window, IntPtr param);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetClassNameW(IntPtr window, char[] name, int size);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetWindowTextW(IntPtr window, char[] text, int size);

    /// <summary>Finds a window of this process whose class name starts with <paramref name="prefix"/>.</summary>
    internal static IntPtr FindWindow(string prefix, bool visibleOnly = false) => Find(window =>
    {
        var name = new char[512];
        var length = GetClassNameW(window, name, name.Length);
        return length > 0 && new string(name, 0, length).StartsWith(prefix, StringComparison.Ordinal);
    }, visibleOnly);

    /// <summary>Finds a window of this process whose title is <paramref name="title"/>.</summary>
    internal static IntPtr FindWindowByTitle(string title, bool visibleOnly = false) => Find(window =>
    {
        var text = new char[512];
        var length = GetWindowTextW(window, text, text.Length);
        return length > 0 && new string(text, 0, length) == title;
    }, visibleOnly);

    private static IntPtr Find(Func<IntPtr, bool> match, bool visibleOnly)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, param) =>
        {
            GetWindowThreadProcessId(window, out var processId);
            if (processId != Environment.ProcessId) return true;
            if (!match(window)) return true;
            if (visibleOnly && !IsWindowVisible(window)) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>The window's outer rectangle (the overlay has no border).</summary>
    internal static Rect RectOf(IntPtr window)
    {
        if (!GetWindowRect(window, out var rect)) return default;
        return new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AttachThreadInput(uint attach, uint attachTo, [MarshalAs(UnmanagedType.Bool)] bool attachFlag);

    [LibraryImport("user32.dll")]
    internal static partial IntPtr SetFocus(IntPtr window);

    /// <summary>Tries to make <paramref name="window"/> foreground; false when this desktop won't allow it.</summary>
    internal static bool Focus(IntPtr window)
    {
        if (window == IntPtr.Zero) return false;
        if (!IsWindow(window)) return false;
        if (GetForegroundWindow() == window) return true;
        ShowWindow(window, 5); // SW_SHOW
        SetForegroundWindow(window);
        if (GetForegroundWindow() == window) return true;

        // Windows only lets the foreground thread move focus. Join it, ask, then leave.
        var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var targetThread = GetWindowThreadProcessId(window, out _);
        if (foregroundThread == 0 || targetThread == 0) return false;
        var joined = foregroundThread != targetThread && AttachThreadInput(foregroundThread, targetThread, true);
        try
        {
            SetForegroundWindow(window);
        }
        finally
        {
            if (joined) AttachThreadInput(foregroundThread, targetThread, false);
        }

        return GetForegroundWindow() == window;
    }

    /// <summary>Waits until <paramref name="condition"/> is true, or returns false after the timeout.</summary>
    internal static bool WaitFor(Func<bool> condition, int milliseconds = 3000)
    {
        var until = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < until)
        {
            // The probe belongs to this thread. Windows sends focus messages to it
            // synchronously when the overlay activates, so sleeping without pumping
            // leaves both windows waiting for each other.
            while (Native.PeekMessageW(out var message, IntPtr.Zero, 0, 0, Native.PM_REMOVE))
            {
                Native.TranslateMessage(message);
                Native.DispatchMessageW(message);
            }
            if (condition()) return true;
            Thread.Sleep(25);
        }

        return condition();
    }

    /// <summary>Polls until the foreground window is <paramref name="window"/>.</summary>
    internal static bool WaitForForeground(IntPtr window, int milliseconds = 3000) =>
        WaitFor(() => GetForegroundWindow() == window, milliseconds);
}
