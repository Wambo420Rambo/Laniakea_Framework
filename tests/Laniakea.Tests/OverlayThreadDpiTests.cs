using System.Runtime.InteropServices;
using Laniakea.Overlay;

namespace Laniakea.Tests;

public sealed partial class OverlayThreadDpiTests
{
    [LibraryImport("user32.dll")]
    private static partial IntPtr GetThreadDpiAwarenessContext();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AreDpiAwarenessContextsEqual(IntPtr left, IntPtr right);

    [Fact]
    [Trait(TestCategories.Name, TestCategories.Windows)]
    public void Overlay_dpi_scope_adopts_per_monitor_awareness_and_restores_prior_mode()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
            Assert.Skip("Per-monitor v2 is unavailable on this version of Windows.");

        // Synchronous, thread-local changes only. No HWND is created or repositioned.
        var original = Native.SetThreadDpiAwarenessContext(new IntPtr(-2)); // system DPI aware
        Assert.NotEqual(IntPtr.Zero, original);
        try
        {
            var previous = Native.UsePerMonitorDpi();
            Assert.NotEqual(IntPtr.Zero, previous);
            try
            {
                Assert.True(AreDpiAwarenessContextsEqual(previous, new IntPtr(-2)));
                Assert.True(AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(),
                    Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2));
            }
            finally
            {
                Native.SetThreadDpiAwarenessContext(previous);
            }

            Assert.True(AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), new IntPtr(-2)));
        }
        finally
        {
            Native.SetThreadDpiAwarenessContext(original);
        }
    }
}
