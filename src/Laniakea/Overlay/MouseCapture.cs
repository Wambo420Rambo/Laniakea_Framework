namespace Laniakea.Overlay;

/// <summary>Keeps button events paired, even when a drag ends outside the overlay.</summary>
internal sealed class MouseCapture(IntPtr window, Func<IntPtr> current, Action<IntPtr> capture, Action release)
{
    private int _held;

    internal bool Active => _held != 0 && current() == window;

    internal void Button(int button, bool down, Action<int, bool> send)
    {
        var mask = 1 << button;
        if (!down && (_held & mask) == 0) return; // already released by polling or cancellation
        if (down && _held == 0 && current() != window) capture(window);
        _held = down ? _held | mask : _held & ~mask;
        send(button, down);

        // Update the bitmask before ReleaseCapture, which can synchronously send WM_CAPTURECHANGED.
        if (!down && _held == 0 && current() == window) release();
    }

    internal void Reconcile(Func<int, bool> buttonDown, Action<int, bool> send, bool foreground = true)
    {
        // With full capture, trust the normal up events. Otherwise Windows may
        // never deliver an up outside our window. Poll only our outstanding downs.
        if (_held == 0 || (foreground && current() == window)) return;
        for (var button = 0; button < 5; button++)
            if ((_held & (1 << button)) != 0 && !buttonDown(button))
                Button(button, false, send);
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
