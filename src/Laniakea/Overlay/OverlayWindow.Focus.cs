using static Laniakea.Overlay.Native;

namespace Laniakea.Overlay;

// Giving the keyboard back: capture the window in front before the overlay
// takes it, and return it when the menu closes or the overlay goes away.
internal sealed partial class OverlayWindow
{
    private IntPtr _lastForeignForeground; // the window that had the keyboard before the overlay took it

    /// <summary>True while the window is shown (not destroyed).</summary>
    internal bool Shown => _shown && Handle != IntPtr.Zero;

    /// <summary>
    /// Remembers the window in front, once a frame. It is the one focus goes
    /// back to if the user clicks into the menu and it closes afterwards.
    /// </summary>
    public void RememberForeground()
    {
        if (_nativeDialogOpen || Handle == IntPtr.Zero) return;
        var front = GetForegroundWindow();
        if (front != IntPtr.Zero && front != Handle) _lastForeignForeground = front;
    }

    /// <summary>
    /// Gives the keyboard back to the window that had it before the overlay
    /// took it. Does nothing if the user moved focus somewhere else after.
    /// </summary>
    public void RestoreFocus()
    {
        if (_nativeDialogOpen || Handle == IntPtr.Zero || GetForegroundWindow() != Handle) return;
        if (_lastForeignForeground == IntPtr.Zero || _lastForeignForeground == Handle
            || !IsWindow(_lastForeignForeground)) return;
        SetForegroundWindow(_lastForeignForeground);
    }

    // Before an activation: what should get focus back when the menu closes.
    private void CaptureForeground()
    {
        var front = GetForegroundWindow();
        if (front != IntPtr.Zero && front != Handle) _lastForeignForeground = front;
    }
}
