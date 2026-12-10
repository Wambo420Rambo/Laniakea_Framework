using System.Runtime.InteropServices;

namespace Laniakea.Benchmarks;

/// <summary>
/// The process's 3D GPU engine utilization from the Windows "GPU Engine" performance
/// counters. Best effort: WARP, a remote session or a counter set that a driver does
/// not publish makes <see cref="Read"/> return NaN, and the report says "n/a".
/// </summary>
internal sealed class GpuMeter : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;
    private const uint PdhStatusValidData = 0x00000000;
    private const uint PdhStatusNewData = 0x00000001;

    private readonly int _processId = Environment.ProcessId;
    private IntPtr _query;
    private IntPtr _counter;
    private bool _usable;

    public GpuMeter()
    {
        if (!OperatingSystem.IsWindows()) return;
        if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0) return;
        if (PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _counter) != 0)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
            return;
        }

        // The first collection primes the rate counters; Read collects again.
        _usable = PdhCollectQueryData(_query) == 0;
    }

    /// <summary>Sum of this process's 3D engine instances, in percent (0-100 per engine), or NaN.</summary>
    public double Read()
    {
        if (!_usable) return double.NaN;
        if (PdhCollectQueryData(_query) != 0) return double.NaN;

        var size = 0u;
        var status = PdhGetFormattedCounterArrayW(_counter, PdhFmtDouble, ref size, out var count, IntPtr.Zero);
        if (status != PdhMoreData || size == 0 || count == 0) return 0;
        if (size > int.MaxValue) return double.NaN;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            status = PdhGetFormattedCounterArrayW(_counter, PdhFmtDouble, ref size, out count, buffer);
            if (status != 0) return double.NaN;

            var itemSize = Marshal.SizeOf<PdhCounterValueItem>();
            var sum = 0d;
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<PdhCounterValueItem>(buffer + i * itemSize);
                var name = Marshal.PtrToStringUni(item.Name) ?? "";
                if (!name.StartsWith($"pid_{_processId}_", StringComparison.Ordinal)) continue;
                if (!name.Contains("engtype_3D", StringComparison.Ordinal)) continue;
                if (item.Value.Status is PdhStatusValidData or PdhStatusNewData) sum += item.Value.DoubleValue;
            }

            return sum;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhCounterValue
    {
        public uint Status;
        public double DoubleValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhCounterValueItem
    {
        public IntPtr Name;
        public PdhCounterValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
    private static extern uint PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr buffer);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
