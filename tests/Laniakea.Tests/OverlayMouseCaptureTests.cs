using Laniakea.Overlay;

namespace Laniakea.Tests;

public sealed class OverlayMouseCaptureTests
{
    private sealed class FakeMouse
    {
        internal readonly IntPtr Window = new(1);
        internal IntPtr Owner;
        internal int Acquires, Releases;
        internal MouseCapture Capture { get; }
        internal readonly List<(int Button, bool Down)> Events = [];

        internal FakeMouse()
        {
            Capture = new MouseCapture(Window, () => Owner, handle =>
            {
                Owner = handle;
                Acquires++;
            }, () =>
            {
                Owner = IntPtr.Zero;
                Releases++;
                Capture!.Lost(Send); // Win32 sends WM_CAPTURECHANGED synchronously
            });
        }

        internal void Send(int button, bool down) => Events.Add((button, down));
    }

    [Fact]
    public void Capture_covers_a_drag_until_the_last_held_button_comes_up()
    {
        var mouse = new FakeMouse();
        mouse.Capture.Button(0, true, mouse.Send);
        mouse.Capture.Button(1, true, mouse.Send);
        mouse.Capture.Button(0, false, mouse.Send);

        Assert.True(mouse.Capture.Active);
        Assert.Equal(1, mouse.Acquires);
        Assert.Equal(0, mouse.Releases);

        mouse.Capture.Button(1, false, mouse.Send);

        Assert.False(mouse.Capture.Active);
        Assert.Equal(1, mouse.Releases);
        Assert.Equal([(0, true), (1, true), (0, false), (1, false)], mouse.Events);
    }

    [Fact]
    public void Losing_capture_releases_held_buttons_without_stealing_it_back()
    {
        var mouse = new FakeMouse();
        mouse.Capture.Button(0, true, mouse.Send);
        mouse.Capture.Button(3, true, mouse.Send);
        mouse.Owner = new IntPtr(2);
        mouse.Capture.Lost(mouse.Send);
        mouse.Capture.Cancel(mouse.Send);

        Assert.False(mouse.Capture.Active);
        Assert.Equal(new IntPtr(2), mouse.Owner);
        Assert.Equal(0, mouse.Releases);
        Assert.Equal([(0, true), (3, true), (0, false), (3, false)], mouse.Events);
    }

    [Fact]
    public void Cancelling_while_we_still_own_capture_clears_and_releases_once()
    {
        var mouse = new FakeMouse();
        mouse.Capture.Button(4, true, mouse.Send);
        mouse.Capture.Cancel(mouse.Send);

        Assert.False(mouse.Capture.Active);
        Assert.Equal(1, mouse.Releases);
        Assert.Equal([(4, true), (4, false)], mouse.Events);
    }
}
