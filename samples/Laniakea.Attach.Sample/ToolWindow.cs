using System.Runtime.InteropServices;
using ImGuiNET;
using static Laniakea.Attach.Sample.Win32;

namespace Laniakea.Attach.Sample;

/// <summary>
/// An ordinary resizable window that feeds ImGui its mouse, keyboard and text.
/// This part is yours in a real program: whatever window and input code it already has.
/// </summary>
internal sealed class ToolWindow : IDisposable
{
    private readonly WindowProc _proc; // kept alive: Windows calls it for as long as the window exists

    public ToolWindow(string title, int width, int height)
    {
        SetProcessDpiAwarenessContext((IntPtr)(-4)); // per-monitor v2: real pixels, and GetDpiForWindow tells the scale
        _proc = Proc;
        var instance = GetModuleHandle(null);
        var className = Marshal.StringToHGlobalUni("LaniakeaAttachSample");
        try
        {
            var windowClass = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(),
                Style = CS_HREDRAW | CS_VREDRAW,
                Proc = Marshal.GetFunctionPointerForDelegate(_proc),
                Instance = instance,
                Cursor = LoadCursor(IntPtr.Zero, 32512),
                ClassName = className,
            };
            RegisterClassExW(ref windowClass);
        }
        finally
        {
            Marshal.FreeHGlobal(className);
        }

        Handle = CreateWindowExW(0, "LaniakeaAttachSample", title, WS_OVERLAPPEDWINDOW | WS_VISIBLE,
            CW_USEDEFAULT, CW_USEDEFAULT, width, height, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        if (Handle == IntPtr.Zero)
            throw new InvalidOperationException($"Couldn't create the window (error {Marshal.GetLastPInvokeError()}).");
    }

    public IntPtr Handle { get; private set; }
    public int Width { get; private set; } = 1;
    public int Height { get; private set; } = 1;

    /// <summary>False once the user closed the window (or <see cref="Close"/> was called).</summary>
    public bool IsOpen => Handle != IntPtr.Zero;

    /// <summary>Raised when the client area changes size.</summary>
    public event Action<int, int>? Resized;

    /// <summary>Windows' scaling of the monitor the window is on: 1 at 100 %, 1.5 at 150 %.</summary>
    public float DpiScale => Handle != IntPtr.Zero && GetDpiForWindow(Handle) is var dpi and > 0 ? dpi / 96f : 1f;

    /// <summary>Handles every waiting message. Call once per frame, before ImGui.NewFrame.</summary>
    public void PumpMessages()
    {
        while (PeekMessageW(out var message, IntPtr.Zero, 0, 0, PM_REMOVE))
        {
            TranslateMessage(message);
            DispatchMessageW(message);
        }
    }

    public void Close()
    {
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
    }

    private IntPtr Proc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam)
    {
        var io = ImGui.GetCurrentContext() != IntPtr.Zero ? ImGui.GetIO() : (ImGuiIOPtr?)null;
        switch (message)
        {
            case WM_SIZE:
                Width = Math.Max(1, (int)((long)lParam & 0xFFFF));
                Height = Math.Max(1, (int)(((long)lParam >> 16) & 0xFFFF));
                Resized?.Invoke(Width, Height);
                break;
            case WM_DESTROY:
                Handle = IntPtr.Zero;
                break;
            case WM_SETFOCUS or WM_KILLFOCUS:
                io?.AddFocusEvent(message == WM_SETFOCUS);
                break;
            case WM_MOUSEMOVE:
                io?.AddMousePosEvent(Low(lParam), High(lParam));
                break;
            case WM_LBUTTONDOWN or WM_LBUTTONUP:
                io?.AddMouseButtonEvent(0, message == WM_LBUTTONDOWN);
                break;
            case WM_RBUTTONDOWN or WM_RBUTTONUP:
                io?.AddMouseButtonEvent(1, message == WM_RBUTTONDOWN);
                break;
            case WM_MBUTTONDOWN or WM_MBUTTONUP:
                io?.AddMouseButtonEvent(2, message == WM_MBUTTONDOWN);
                break;
            case WM_MOUSEWHEEL:
                io?.AddMouseWheelEvent(0f, High((nint)wParam) / 120f);
                break;
            case WM_KEYDOWN or WM_SYSKEYDOWN or WM_KEYUP or WM_SYSKEYUP:
                var key = Keys.Of((int)(ulong)wParam);
                if (key != ImGuiKey.None) io?.AddKeyEvent(key, message is WM_KEYDOWN or WM_SYSKEYDOWN);
                break;
            case WM_CHAR:
                io?.AddInputCharacterUTF16((ushort)wParam);
                break;
            case WM_SETCURSOR when Low(lParam) == 1 && io is not null: // over the client area: ImGui's cursor
                SetCursor(LoadCursor(IntPtr.Zero, ImGui.GetMouseCursor() switch
                {
                    ImGuiMouseCursor.TextInput => 32513,
                    ImGuiMouseCursor.Hand => 32649,
                    ImGuiMouseCursor.ResizeNWSE => 32642,
                    ImGuiMouseCursor.ResizeEW => 32644,
                    ImGuiMouseCursor.ResizeNS => 32645,
                    _ => 32512,
                }));
                return 1;
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    public void Dispose() => Close();

    /// <summary>The keys the menu uses: Ctrl, Shift, Alt, letters, digits, arrows and the editing keys.</summary>
    private static class Keys
    {
        public static ImGuiKey Of(int vk) => vk switch
        {
            >= 0x41 and <= 0x5A => ImGuiKey.A + (vk - 0x41),
            >= 0x30 and <= 0x39 => ImGuiKey._0 + (vk - 0x30),
            >= 0x70 and <= 0x7B => ImGuiKey.F1 + (vk - 0x70),
            0x10 => ImGuiKey.ModShift,
            0x11 => ImGuiKey.ModCtrl,
            0x12 => ImGuiKey.ModAlt,
            0x09 => ImGuiKey.Tab,
            0x0D => ImGuiKey.Enter,
            0x1B => ImGuiKey.Escape,
            0x08 => ImGuiKey.Backspace,
            0x2E => ImGuiKey.Delete,
            0x20 => ImGuiKey.Space,
            0x25 => ImGuiKey.LeftArrow,
            0x27 => ImGuiKey.RightArrow,
            0x26 => ImGuiKey.UpArrow,
            0x28 => ImGuiKey.DownArrow,
            0x24 => ImGuiKey.Home,
            0x23 => ImGuiKey.End,
            0x2D => ImGuiKey.Insert,
            _ => ImGuiKey.None,
        };
    }
}
