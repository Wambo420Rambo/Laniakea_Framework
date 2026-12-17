using System.Runtime.InteropServices;

namespace Laniakea.Overlay;

// Finding, following and focusing the target window; per-monitor DPI.
internal static partial class Native
{
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int SW_HIDE = 0, SW_SHOWNOACTIVATE = 4;
    public const uint WM_DPICHANGED = 0x02E0;
    public const uint SWP_NOACTIVATE = 0x0010, SWP_NOZORDER = 0x0004, SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001;
    public const uint GW_OWNER = 4;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);
    public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new(-4);

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    // The overlay owns a render thread, not the process. Do not change the DPI default
    // of the app that loaded us, and do not depend on that app's default DPI mode.
    public static IntPtr UsePerMonitorDpi()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)) return IntPtr.Zero;
        var previous = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        return previous != IntPtr.Zero ? previous : SetThreadDpiAwarenessContext(new IntPtr(-3)); // per-monitor v1
    }

    [LibraryImport("user32.dll")]
    public static partial IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    /// <summary>Calls <paramref name="callback"/> for each top-level window (return 1 to go on) with <paramref name="param"/>.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static unsafe partial bool EnumWindows(delegate* unmanaged<IntPtr, IntPtr, int> callback, IntPtr param);

    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(IntPtr window);

    [LibraryImport("user32.dll")]
    public static partial IntPtr GetWindow(IntPtr window, uint command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetClientRect(IntPtr window, out NativeRect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ClientToScreen(IntPtr window, ref Point point);

    [LibraryImport("user32.dll")]
    public static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int GetClassNameW(IntPtr window, [Out] char[] name, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    // Frame-rate cap waits: a high-resolution waitable timer sleeps the rest of the frame
    // without burning CPU. The handle lives for the process; the overlay has one render
    // thread, so one timer is enough.
    private const uint CreateWaitableTimerHighResolution = 0x00000002;
    private const uint TimerAllAccess = 0x001F0003;
    private const uint Infinite = 0xFFFFFFFF;
    private static readonly Lazy<IntPtr> FrameTimer = new(() =>
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134)
            ? CreateWaitableTimerExW(IntPtr.Zero, null, CreateWaitableTimerHighResolution, TimerAllAccess)
            : IntPtr.Zero);

    /// <summary>Sleeps about <paramref name="seconds"/> with a high-resolution timer. False if it can't wait.</summary>
    public static bool Delay(double seconds)
    {
        if (seconds <= 0) return true;
        var timer = FrameTimer.Value;
        if (timer == IntPtr.Zero) return false;
        var due = -(long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond);
        if (!SetWaitableTimer(timer, due < 0 ? due : -1, 0, IntPtr.Zero, IntPtr.Zero, false)) return false;
        return WaitForSingleObject(timer, Infinite) == 0;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWaitableTimer(IntPtr timer, in long dueTime, int period,
        IntPtr completionRoutine, IntPtr argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial uint WaitForSingleObject(IntPtr handle, uint milliseconds);
}
