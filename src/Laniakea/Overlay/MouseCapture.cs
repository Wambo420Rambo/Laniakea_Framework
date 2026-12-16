namespace Laniakea.Overlay;

/// <summary>Keeps button events paired, even when a drag ends outside the overlay.</summary>
internal sealed class MouseCapture(IntPtr window, Func<IntPtr> current, Action<IntPtr> capture, Action release)
{
    private int _held;

    internal bool Active => _held != 0 && current() == window;

    internal void Button(int button, bool down, Action<int, bool> send)
    {
        if (down && _held == 0 && current() != window) capture(window);
        var mask = 1 << button;
        _held = down ? _held | mask : _held & ~mask;
        send(button, down);

        // Update the bitmask before ReleaseCapture, which can synchronously send WM_CAPTURECHANGED.
        if (!down && _held == 0 && current() == window) release();
    }

    internal void Cancel(Action<int, bool> send)
    {
        Lost(send);
        if (current() == window) release();
    }

    internal void Lost(Action<int, bool> send)
    {
        var held = _held;
        _held = 0;
        for (var button = 0; button < 5; button++)
            if ((held & (1 << button)) != 0) send(button, false);
    }
}
