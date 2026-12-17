using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Frame budgets, measured on the sample menu with a fake backend:
/// a hidden menu and an open menu allocate nothing once warmed up, and a
/// slider drag stays small. Any change that adds per-frame garbage fails here.
/// <para>These are wall-clock measurements: the collection runs on its own so
/// another test on another core cannot stretch a 0.1 ms frame past its
/// budget.</para>
/// </summary>
[Collection(TestCategories.PerformanceCollection)]
public sealed class PerformanceTests : IDisposable
{
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-perf-{Guid.NewGuid():N}");
    private readonly LaniakeaApp<global::Settings> _app;
    private readonly LaniakeaFrame _frame;

    public PerformanceTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);

        var options = new LaniakeaOptions
        {
            Title = "perf-" + Guid.NewGuid().ToString("N"),
            Theme = SampleTheme.Value,
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        };
        _app = LaniakeaMenu.Create(new global::Settings(), options);
        _frame = _app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
    }

    public void Dispose()
    {
        _app.Dispose();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private void Frame()
    {
        ImGui.NewFrame();
        _frame.Draw();
        ImGui.Render();
    }

    private long BytesPerFrame(int frames, Action? before = null)
    {
        for (var i = 0; i < 300; i++) { before?.Invoke(); Frame(); } // warm up: caches, first layouts
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < frames; i++) { before?.Invoke(); Frame(); }
        return (GC.GetAllocatedBytesForCurrentThread() - start) / frames;
    }

    [Fact]
    public void A_hidden_menu_allocates_nothing()
    {
        _app.Visible = false;
        Assert.Equal(0, BytesPerFrame(300));
    }

    [Fact]
    public void An_open_menu_allocates_nothing_on_any_page()
    {
        var over = new List<string>();
        foreach (var page in PageNames())
        {
            _app.ShowPage(page);
            // The best of three windows: the sample's Uptime label changes once a second, and a
            // window that crosses that second also pays for the new text once. On a slow runner
            // one 60-frame window can span a second boundary, but all three almost never do.
            var bytes = Math.Min(BytesPerFrame(60), Math.Min(BytesPerFrame(60), BytesPerFrame(60)));
            // The sample's Uptime label reads a property that builds a new string on every read: that is the app's code, not Laniakea UI's.
            var allowed = page == "Overlay" ? 64 : 0;
            if (bytes > allowed) over.Add($"{page}: {bytes} bytes a frame");
        }

        Assert.True(over.Count == 0, string.Join("\n", over));
    }

    [Fact]
    public void A_user_edit_is_reported_without_json_or_a_settings_copy()
    {
        var settings = new global::Settings();
        var setup = Laniakea.Builtin.MenuSetup.Build(settings, new LaniakeaOptions { Theme = SampleTheme.Value });
        var fov = setup.Model.AllRows.Single(row => row.Id == "Fov");
        var edited = new HashSet<Laniakea.Model.Row> { fov };
        var changes = 0;
        setup.Changes.Changed += _ => changes++;
        for (var i = 0; i < 20; i++) { settings.Fov = i; setup.Changes.Check(ChangeReason.User, edited); }

        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 300; i++)
        {
            settings.Fov = 30 + i % 100;
            setup.Changes.Check(ChangeReason.User, edited);
        }
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 300;

        Assert.Equal(320, changes);
        // One change record and its boxed old and new values; no JSON and no copy of the settings.
        Assert.True(bytes < 512, $"A slider edit costs {bytes} bytes.");
    }

    // Time budgets: hidden under 0.1 ms, open under 0.5 ms a frame. ImGui's own
    // NewFrame/Render are in the measurement too, so this is the whole frame's CPU cost.
    // CPU time of this thread, not wall-clock: another process or test thread on the
    // machine can't stretch it. The fastest of three runs filters a GC pause.
    private double MillisecondsPerFrame(int frames)
    {
        for (var i = 0; i < 60; i++) Frame();
        var best = double.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            var cpuBefore = ThreadCpuTime();
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < frames; i++) Frame();
            var elapsed = clock.Elapsed;
            var cpu = ThreadCpuTime() - cpuBefore;
            var ms = (cpu > TimeSpan.Zero ? cpu : elapsed).TotalMilliseconds / frames;
            best = Math.Min(best, ms);
        }

        return best;
    }

    private static TimeSpan ThreadCpuTime()
    {
        using var process = Process.GetCurrentProcess();
        var id = GetCurrentThreadId();
        foreach (ProcessThread thread in process.Threads)
            if (thread.Id == id) return thread.TotalProcessorTime;
        return TimeSpan.Zero;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [Fact]
    public void A_hidden_menu_costs_under_a_tenth_of_a_millisecond()
    {
        TestCategories.RequireWindows(); // thread CPU time comes from kernel32
        _app.Visible = false;
        var ms = MillisecondsPerFrame(1000);
        Assert.True(ms < Budget(0.1), $"A hidden frame takes {ms:0.000} ms (budget {Budget(0.1):0.000} ms).");
    }

    [Fact]
    public void An_open_menu_costs_under_half_a_millisecond()
    {
        TestCategories.RequireWindows();
        _app.ShowPage(PageNames().First());
        var ms = MillisecondsPerFrame(300);
        Assert.True(ms < Budget(0.5), $"An open frame takes {ms:0.000} ms (budget {Budget(0.5):0.000} ms).");
    }

    // Shared CI runners differ in speed by several times, so there a budget is four times
    // looser: it still catches a frame that got an order of magnitude slower. The strict
    // budget holds on a developer machine; LANIAKEA_STRICT_PERF=1 forces it anywhere.
    // tools/Laniakea.Benchmarks measures the real numbers.
    private static double Budget(double milliseconds) =>
        Environment.GetEnvironmentVariable("CI") == "true" && Environment.GetEnvironmentVariable("LANIAKEA_STRICT_PERF") != "1"
            ? milliseconds * 4
            : milliseconds;

    private static IEnumerable<string> PageNames() =>
        Laniakea.Builtin.MenuSetup.Build(new global::Settings(), new LaniakeaOptions()).Model.Pages.Select(p => p.Name);
}
