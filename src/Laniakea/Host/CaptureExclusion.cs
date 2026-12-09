using System.Runtime.InteropServices;

namespace Laniakea.Host;

/// <summary>
/// <see cref="LaniakeaOptions.ExcludeFromCapture"/>: Windows' documented display
/// affinity flag (<c>SetWindowDisplayAffinity</c> with <c>WDA_EXCLUDEFROMCAPTURE</c>)
/// on the overlay's own window. Nothing else.
/// </summary>
internal static partial class CaptureExclusion
{
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    /// <summary>
    /// Sets the flag on the overlay window <paramref name="window"/>. False if
    /// Windows refused it. The window must already be shown: Laniakea UI applies this
    /// right after <see cref="Laniakea.Overlay.OverlayWindow.Show"/>.
    /// </summary>
    public static bool Apply(IntPtr window) =>
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) && window != IntPtr.Zero
        && IsWindowVisible(window)
        && SetWindowDisplayAffinity(window, WDA_EXCLUDEFROMCAPTURE);

    /// <summary>True when <paramref name="window"/> currently has the exclude-from-capture flag.</summary>
    internal static bool IsApplied(IntPtr window) =>
        window != IntPtr.Zero && GetWindowDisplayAffinity(window, out var affinity) && affinity == WDA_EXCLUDEFROMCAPTURE;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);
}
