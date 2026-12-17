using Laniakea.Host;
using Laniakea.Overlay;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Real Windows, no fakes: a real window is made, found, measured and hidden
/// from capture. Skipped everywhere but Windows (run <c>dotnet test</c> on a PC).
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
[Trait(TestCategories.Name, TestCategories.Windows)]
public sealed class WindowsOnlyTests
{
    private static void WindowsOnly() => TestCategories.RequireWindows();

    [Fact]
    public void A_real_window_is_found_by_its_class_and_measured()
    {
        WindowsOnly();
        using var window = new OverlayWindow("laniakea-test");
        window.Place(new Rect(120, 80, 640, 360));
        var windows = new Win32Windows();

        Assert.Equal(window.Handle, windows.Find(null, Environment.ProcessId, window.ClassName));
        Assert.Equal(IntPtr.Zero, windows.Find(null, Environment.ProcessId, "NoSuchClass"));
        Assert.DoesNotContain("Laniakea", window.ClassName);
        Assert.DoesNotContain("laniakea-test", window.ClassName);
        Assert.NotEqual(0, DesktopProbe.GetWindowLongPtr(window.Handle, -20).ToInt64() & 0x80); // WS_EX_TOOLWINDOW: out of Alt+Tab
        Assert.True(windows.TryGetClientArea(window.Handle, out var area, out var visibility));
        Assert.Equal(WindowVisibility.Visible, visibility);
        Assert.Equal(new Rect(120, 80, 640, 360), area);
        Assert.Equal(Environment.ProcessId, windows.ProcessOf(window.Handle));
    }

    // An exception in a message handler is reported and
    // never crosses the native window procedure (which would end the process).
    [Fact]
    public void An_error_in_a_window_message_handler_is_reported_not_thrown_to_windows()
    {
        WindowsOnly();
        using var window = new OverlayWindow("laniakea-test");
        Exception? reported = null;
        window.Faulted = error => reported = error;
        window.Resized += (_, _) => throw new InvalidOperationException("resize handler");

        window.Place(new Rect(10, 10, 300, 200)); // SetWindowPos sends WM_SIZE right away

        Assert.IsType<InvalidOperationException>(reported);
        Assert.True(new Win32Windows().TryGetClientArea(window.Handle, out var area, out _));
        Assert.Equal(new Rect(10, 10, 300, 200), area);
    }

    [Fact]
    public void A_closed_window_is_reported_gone()
    {
        WindowsOnly();
        var window = new OverlayWindow("laniakea-test");
        window.Place(new Rect(0, 0, 200, 100));
        var handle = window.Handle;
        window.Dispose();
        Assert.False(new Win32Windows().TryGetClientArea(handle, out _, out _));
    }

    [Fact]
    public void A_process_with_no_windows_finds_nothing()
    {
        WindowsOnly();
        // A process id that can't exist: Windows' ids are multiples of 4.
        Assert.Equal(IntPtr.Zero, new Win32Windows().Find(null, 4 * 1_000_000 + 3, null));
    }

    [Fact]
    public void The_overlay_window_can_be_hidden_from_capture()
    {
        WindowsOnly();
        Assert.SkipUnless(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), "Needs Windows 10 2004 or later.");
        using var window = new OverlayWindow("laniakea-test");
        window.Place(new Rect(0, 0, 200, 100));
        Assert.True(CaptureExclusion.Apply(window.Handle));
        Assert.True(CaptureExclusion.IsApplied(window.Handle));
    }

    [Fact]
    public void Capture_exclusion_is_applied_after_Show_in_the_production_order()
    {
        WindowsOnly();
        Assert.SkipUnless(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041), "Needs Windows 10 2004 or later.");
        using var window = new OverlayWindow("laniakea-order-test");
        Assert.False(CaptureExclusion.Apply(window.Handle)); // a hidden window is refused
        Assert.False(CaptureExclusion.IsApplied(window.Handle));

        Assert.True(LaniakeaOverlay.ShowOverlayWindow(window, activate: false, excludeFromCapture: true));
        Assert.True(DesktopProbe.IsWindowVisible(window.Handle));
        Assert.True(CaptureExclusion.IsApplied(window.Handle));
    }

    [Fact]
    public void The_tracker_follows_a_real_window_by_process_id()
    {
        WindowsOnly();
        using var window = new OverlayWindow("laniakea-test");
        window.Place(new Rect(300, 200, 800, 450));
        var tracker = new TargetTracker(new LaniakeaOptions { TargetProcessId = Environment.ProcessId, TargetWindowClass = window.ClassName },
            new Win32Windows());
        tracker.Update(0);
        Assert.True(tracker.Showing);
        Assert.Equal(new Rect(300, 200, 800, 450), tracker.Area);
    }
}
