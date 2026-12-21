using System.Globalization;
using Laniakea.Host;

namespace Laniakea.Overlay;

/// <summary>Telling the user, once, that the overlay draws on the CPU because the GPU failed.</summary>
internal static class SoftwareRendering
{
    /// <summary>
    /// Reports a fallback to WARP: one notice and one log line per app, so a device
    /// recovery doesn't say it again. True if this call reported it.
    /// </summary>
    public static bool Report(Faults.State faults, int hresult)
    {
        if (Interlocked.Exchange(ref faults.SoftwareRenderingReported, 1) != 0) return false;
        var code = "0x" + hresult.ToString("X8", CultureInfo.InvariantCulture);
        faults.Warned?.Invoke($"The GPU couldn't make a Direct3D 11 device ({code}), so the overlay draws in software (WARP). It works, but uses more CPU.");
        if (faults.Notices is { } notices)
            Notifications.Show(notices, "No usable GPU: the overlay draws in software.", NoticeKind.Info);
        return true;
    }
}