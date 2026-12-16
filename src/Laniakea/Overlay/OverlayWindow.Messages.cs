using System.Runtime.InteropServices;
using static Laniakea.Overlay.Native;

namespace Laniakea.Overlay;

// The window procedure: what the overlay does with each message Windows sends it.
internal sealed partial class OverlayWindow
{
    // Windows calls this from native code: a managed exception must never cross it (it would end the
    // process). An error is reported (Faulted) and the message gets Windows' default handling.
    private IntPtr Proc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam)
    {
        try
        {
            return OnMessage(window, message, wParam, lParam);
        }
        catch (Exception error)
        {
            try
            {
                Faulted?.Invoke(error);
            }
            catch (Exception)
            {
                // Reporting failed too; still never cross the callback.
            }

            return DefWindowProcW(window, message, wParam, lParam);
        }
    }

    private IntPtr OnMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam)
    {
        if (!_nativeDialogOpen && Input?.Handle(message, wParam, lParam) == true) return IntPtr.Zero;
        switch (message)
        {
            case WM_SIZE:
                var size = (nint)lParam;
                if ((ulong)wParam is 0 or 2) // restored or maximized
                {
                    Width = size.ToInt32() & 0xFFFF;
                    Height = (size.ToInt32() >> 16) & 0xFFFF;
                    Resized?.Invoke(Width, Height);
                }

                break;
            case WM_DPICHANGED when !Following:
                // Moved to a monitor with another scale: take the size Windows suggests.
                var suggested = Marshal.PtrToStructure<NativeRect>(lParam);
                SetWindowPos(window, HWND_TOPMOST, suggested.Left, suggested.Top, suggested.Right - suggested.Left,
                    suggested.Bottom - suggested.Top, PlacementFlags);
                return IntPtr.Zero;
            case WM_DESTROY:
                Handle = IntPtr.Zero;
                Destroyed?.Invoke();
                break;
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }
}
