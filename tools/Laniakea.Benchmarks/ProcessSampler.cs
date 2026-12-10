using System.Diagnostics;

namespace Laniakea.Benchmarks;

/// <summary>What the process cost over a wall-clock window, measured from outside the render loop.</summary>
internal sealed record WindowSample(
    double Seconds,
    double CpuPercentOfAllCores,
    double GpuPercentAverage,
    double GpuPercentMax,
    long WorkingSetBytes,
    long PrivateBytes,
    long ManagedHeapBytes,
    int Threads,
    int ThreadsMax,
    int Handles,
    double AllocatedMegabytesPerSecond,
    long Frames,
    double FramesPerSecond);

internal static class ProcessSampler
{
    /// <summary>
    /// Samples the current process for <paramref name="duration"/>. CPU is normalized
    /// to all logical cores, the way Task Manager shows it; GPU is the sum of this
    /// process's 3D engine instances (NaN when the counters are unavailable).
    /// </summary>
    public static WindowSample Measure(TimeSpan duration, Func<long>? frames = null, int intervalMilliseconds = 250)
    {
        using var process = Process.GetCurrentProcess();
        using var gpu = new GpuMeter();
        process.Refresh();

        var cpuStart = process.TotalProcessorTime;
        var allocatedStart = GC.GetTotalAllocatedBytes(precise: false);
        var framesStart = frames?.Invoke() ?? 0;
        var clock = Stopwatch.StartNew();
        var gpuSum = 0d;
        var gpuMax = 0d;
        var gpuSamples = 0;
        var threadSamples = new List<int>(64);

        while (clock.Elapsed < duration)
        {
            var remaining = duration - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) break;
            Thread.Sleep((int)Math.Min(intervalMilliseconds, Math.Max(1, remaining.TotalMilliseconds)));
            process.Refresh();
            threadSamples.Add(process.Threads.Count);
            var gpuPercent = gpu.Read();
            if (double.IsFinite(gpuPercent))
            {
                gpuSum += gpuPercent;
                gpuMax = Math.Max(gpuMax, gpuPercent);
                gpuSamples++;
            }
        }

        var seconds = Math.Max(clock.Elapsed.TotalSeconds, 1e-9);
        process.Refresh();
        var cpu = process.TotalProcessorTime - cpuStart;
        var framesEnd = frames?.Invoke() ?? 0;
        var allocated = GC.GetTotalAllocatedBytes(precise: false) - allocatedStart;
        var threads = threadSamples.Count == 0 ? process.Threads.Count : Median(threadSamples);
        var threadsMax = threadSamples.Count == 0 ? process.Threads.Count : threadSamples.Max();

        return new WindowSample(
            seconds,
            cpu.TotalSeconds / seconds / Math.Max(1, Environment.ProcessorCount) * 100,
            gpuSamples == 0 ? double.NaN : gpuSum / gpuSamples,
            gpuSamples == 0 ? double.NaN : gpuMax,
            process.WorkingSet64,
            process.PrivateMemorySize64,
            GC.GetTotalMemory(forceFullCollection: false),
            threads,
            threadsMax,
            process.HandleCount,
            allocated / 1024d / 1024d / seconds,
            framesEnd - framesStart,
            (framesEnd - framesStart) / seconds);
    }

    private static int Median(List<int> values)
    {
        values.Sort();
        return values[values.Count / 2];
    }
}
