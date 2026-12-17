using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Laniakea.Benchmarks;

/// <summary>The machine and build a benchmark ran on: without these the numbers mean nothing.</summary>
internal sealed record EnvironmentInfo(
    string Cpu,
    string Gpu,
    ulong RamBytes,
    int ScreenWidth,
    int ScreenHeight,
    int RefreshHz,
    string Os,
    string Framework,
    string Architecture,
    int LogicalProcessors,
    string Build,
    string Source)
{
    public static EnvironmentInfo Capture(string? repository) => new(
        CpuName(),
        GpuName(),
        PhysicalMemoryBytes(),
        GetSystemMetrics(SM_CXSCREEN),
        GetSystemMetrics(SM_CYSCREEN),
        RefreshRate(),
        RuntimeInformation.OSDescription,
        RuntimeInformation.FrameworkDescription,
        RuntimeInformation.ProcessArchitecture.ToString(),
        Environment.ProcessorCount,
        BuildConfiguration(),
        GitSource(repository));

    private static string GitSource(string? repository)
    {
        if (repository is null) return "unknown (no checkout)";
        var commit = Git("rev-parse", "--short=12", "HEAD");
        if (commit is null || commit.Length < 7 || !commit.All(Uri.IsHexDigit)) return "unknown";
        return Git("status", "--porcelain") switch
        {
            null => commit + " (worktree state unknown)",
            "" => commit,
            _ => commit + " (working tree modified)",
        };

        string? Git(params string[] args)
        {
            var start = new ProcessStartInfo("git")
            {
                WorkingDirectory = repository,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var arg in args) start.ArgumentList.Add(arg);
            try
            {
                using var process = Process.Start(start);
                if (process is null) return null;
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(3000))
                {
                    process.Kill();
                    return null;
                }
                _ = error.GetAwaiter().GetResult();
                return process.ExitCode == 0 ? output.GetAwaiter().GetResult().Trim() : null;
            }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
            {
                return null;
            }
        }
    }

    private static string BuildConfiguration()
    {
#if DEBUG
        return "Debug (numbers are not representative)";
#else
        return "Release";
#endif
    }

    private static string CpuName()
    {
        if (!OperatingSystem.IsWindows()) return "unknown";
        return Registry.GetValue(
            @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
            "ProcessorNameString", null) as string ?? "unknown";
    }

    private static ulong PhysicalMemoryBytes() =>
        GetPhysicallyInstalledSystemMemory(out var kilobytes) ? kilobytes * 1024UL : 0;

    private static int RefreshRate()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var dc = GetDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return 0;
        try
        {
            return GetDeviceCaps(dc, VREFRESH);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, dc);
        }
    }

    private static string GpuName()
    {
        if (!OperatingSystem.IsWindows()) return "unknown";
        var device = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
        if (!EnumDisplayDevicesW(null, 0, ref device, 0)) return "unknown";
        return string.IsNullOrWhiteSpace(device.DeviceString) ? "unknown" : device.DeviceString.Trim();
    }

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const int VREFRESH = 116;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int cb;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;

        public int StateFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevicesW(string? device, uint desktop, ref DisplayDevice display, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr dc, int index);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);
}
