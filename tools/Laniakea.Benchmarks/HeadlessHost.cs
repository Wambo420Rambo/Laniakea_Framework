using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Benchmarks;

/// <summary>A backend that records nothing: the headless frames only need ImGui's draw data.</summary>
internal sealed class NullBackend : ILaniakeaBackend
{
    private int _texture = 1000;

    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => new(++_texture);

    public void DestroyTexture(IntPtr texture) { }

    public bool RebuildFonts(Action addFonts) => true;

    public void Close() { }
}

internal sealed record FrameMeasurement(
    double CpuMillisecondsPerFrame,
    double WallMillisecondsPerFrame,
    double BytesPerFrame,
    long Gen0Collections,
    long Gen1Collections,
    long Gen2Collections,
    double FramesPerSecondWall);

/// <summary>One app, one ImGui context, no window: the same setup the frame-budget tests use.</summary>
internal sealed class HeadlessHost<TSettings> : IDisposable where TSettings : class
{
    private readonly IntPtr _context;

    public HeadlessHost(TSettings settings, LaniakeaOptions options, Vector2? displaySize = null)
        : this(CreateContext(displaySize), LaniakeaMenu.Create(settings, options))
    {
    }

    /// <summary>For an app whose factory already builds its own options and layout (the Astra and Wayfinder samples).</summary>
    public static HeadlessHost<TSettings> For(Func<LaniakeaApp<TSettings>> create, Vector2? displaySize = null)
    {
        var context = CreateContext(displaySize);
        var app = create();
        return new HeadlessHost<TSettings>(context, app);
    }

    private HeadlessHost(IntPtr context, LaniakeaApp<TSettings> app)
    {
        _context = context;
        App = app;
        Frame = App.Attach(new NullBackend());
        Fonts.UseBuiltIn();
    }

    private static IntPtr CreateContext(Vector2? displaySize)
    {
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.DisplaySize = displaySize ?? new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        // Match DX11: accept draw commands with base-vertex offsets when ImGui
        // splits 16-bit index ranges. The null backend does not replay the data.
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
        unsafe { io.NativePtr->IniFilename = null; }
        return context;
    }

    public LaniakeaApp<TSettings> App { get; }

    public LaniakeaFrame Frame { get; }

    public void Draw()
    {
        ImGui.NewFrame();
        Frame.Draw();
        ImGui.Render();
        Frame.CompleteFrame(); // no GPU submission; the headless host discards the draw data
    }

    /// <summary>Warms up, then measures the thread's CPU time, allocations and GC counts over <paramref name="frames"/> frames.</summary>
    public FrameMeasurement Measure(int warmup, int frames, Action<int>? beforeFrame = null)
    {
        for (var i = 0; i < warmup; i++)
        {
            beforeFrame?.Invoke(i);
            Draw();
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var cpuStart = ThreadCpuTime();
        var allocatedStart = GC.GetAllocatedBytesForCurrentThread();
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            beforeFrame?.Invoke(i);
            Draw();
        }

        clock.Stop();
        var cpu = ThreadCpuTime() - cpuStart;
        var milliseconds = clock.Elapsed.TotalMilliseconds;
        return new FrameMeasurement(
            (cpu > TimeSpan.Zero ? cpu.TotalMilliseconds : milliseconds) / frames,
            milliseconds / frames,
            (GC.GetAllocatedBytesForCurrentThread() - allocatedStart) / (double)frames,
            GC.CollectionCount(0) - gen0,
            GC.CollectionCount(1) - gen1,
            GC.CollectionCount(2) - gen2,
            frames / Math.Max(clock.Elapsed.TotalSeconds, 1e-9));
    }

    /// <summary>Runs <see cref="Measure"/> a few times and keeps the run with the lowest thread CPU time (a GC pause or another process can only add time).</summary>
    public FrameMeasurement MeasureBest(int warmup, int frames, Action<int>? beforeFrame = null, int runs = 3)
    {
        FrameMeasurement? best = null;
        for (var run = 0; run < Math.Max(1, runs); run++)
        {
            var measure = Measure(warmup, frames, beforeFrame);
            if (best is null || measure.CpuMillisecondsPerFrame < best.CpuMillisecondsPerFrame) best = measure;
        }

        return best!;
    }

    public void Dispose()
    {
        App.Dispose();
        ImGui.DestroyContext(_context);
    }

    private static TimeSpan ThreadCpuTime()
    {
        if (!NativeMethods.GetThreadTimes(NativeMethods.CurrentThread, out var creation, out var exit, out var kernel, out var user))
            return TimeSpan.Zero;
        var ticks = kernel.ToUInt64() + user.ToUInt64();
        return TimeSpan.FromTicks((long)ticks); // FILETIME is 100 ns, the same as TimeSpan ticks
    }
}

internal static class NativeMethods
{
    /// <summary>The pseudo handle for the calling thread; GetThreadTimes accepts it without opening a handle.</summary>
    public static readonly IntPtr CurrentThread = new(-2);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetThreadTimes(IntPtr thread, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);

    [StructLayout(LayoutKind.Sequential)]
    public struct FileTime
    {
        public uint Low;
        public uint High;
        public readonly ulong ToUInt64() => ((ulong)High << 32) | Low;
    }
}
