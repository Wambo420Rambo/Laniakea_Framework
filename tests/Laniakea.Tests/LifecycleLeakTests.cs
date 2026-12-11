using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Starting and stopping again and again: the menu, its bridge and a connected
/// game leave no threads, handles or app objects behind. The headless half runs
/// everywhere; the real-overlay half also counts windows and GDI/USER objects
/// and only runs on an idle desktop (<see cref="TestCategories.RequireDesktop"/>).
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class LifecycleLeakTests : IDisposable
{
    public sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 180)] public float Fov = 90;
    }

    private const int Cycles = 20;

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-leak-{Guid.NewGuid():N}");

    public LifecycleLeakTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Until(Func<bool> condition, LaniakeaFrame frame, LaniakeaLink? link = null)
    {
        var deadline = Environment.TickCount64 + 5000;
        while (!condition())
        {
            Frame(frame);
            link?.Poll();
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(5);
        }
    }

    private static (int Threads, int Handles) Count()
    {
        // Finalizers close what a dropped object still held; anything left after this is really held.
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Thread.Sleep(100); // threads that were told to stop get a moment to end
        using var process = Process.GetCurrentProcess();
        return (process.Threads.Count, process.HandleCount);
    }

    // One full life: attach, open the bridge, a game connects and gets a change,
    // the game goes away, the menu closes and saves. The app is only reachable
    // through the returned weak reference.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference OneLife(string title, string pipe)
    {
        var settings = new Sample();
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = title, // the same title every time: the single-instance lock must be free again
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            ErrorDialog = ErrorDialog.Never,
        });
        var bridge = app.OpenBridge(pipe);
        bridge.CloseWhenGameExits = false;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        using (var link = LaniakeaLink.Connect(pipe))
        {
            Until(() => bridge.Connected && link.Connected, frame, link);
            var next = settings.Fov + 1;
            app.Set(s => s.Fov, next);
            Until(() => Math.Abs(link.Get("Fov", -1f) - next) < 0.001f, frame, link);
        }

        Until(() => !bridge.Connected, frame);
        app.Dispose();
        Assert.False(app.IsRunning);
        Assert.True(app.Closed.IsCompleted, "Closed did not complete after Dispose.");
        return new WeakReference(app);
    }

    [Fact]
    public void Twenty_start_stop_cycles_with_a_bridge_leave_no_threads_handles_or_apps_behind()
    {
        var title = "leak-" + Guid.NewGuid().ToString("N");
        var pipe = "leak-" + Guid.NewGuid().ToString("N")[..12];

        // The first lives warm up the runtime: JIT, the thread pool, pipe and timer infrastructure.
        for (var i = 0; i < 3; i++) OneLife(title, pipe);
        var (threadsBefore, handlesBefore) = Count();

        var apps = new List<WeakReference>(Cycles);
        for (var i = 0; i < Cycles; i++) apps.Add(OneLife(title, pipe));
        var (threadsAfter, handlesAfter) = Count();

        // One leaked thread or handle per life would be +20; the slack is runtime noise (thread pool, timers).
        Assert.True(threadsAfter - threadsBefore < 5,
            $"{Cycles} start/stop cycles left {threadsAfter - threadsBefore} threads behind ({threadsBefore} → {threadsAfter}).");
        Assert.True(handlesAfter - handlesBefore < 15,
            $"{Cycles} start/stop cycles left {handlesAfter - handlesBefore} handles behind ({handlesBefore} → {handlesAfter}).");

        // LaniakeaContext.Current keeps the newest app's context until another menu
        // makes its own current: one app at most, by design. Every older one must be gone.
        var aliveAt = apps.SkipLast(1).Select((reference, index) => reference.IsAlive ? index : -1).Where(index => index >= 0).ToList();
        Assert.True(aliveAt.Count == 0,
            $"{aliveAt.Count} of {Cycles - 1} older closed apps are still reachable (lives {string.Join(", ", aliveAt)}): something static holds on to them.");
    }

    // F6: a plugin that hot-reloads connects and disposes its link again and again
    // against one running menu. Dispose waits for the link's threads, so none pile up.
    [Fact]
    public void A_hundred_link_reconnects_leave_no_threads_or_handles_behind()
    {
        var pipe = "relink-" + Guid.NewGuid().ToString("N")[..12];
        var settings = new Sample();
        using var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "relink-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            ErrorDialog = ErrorDialog.Never,
        });
        var bridge = app.OpenBridge(pipe);
        bridge.CloseWhenGameExits = false;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        void OneLink()
        {
            var link = LaniakeaLink.Connect(pipe);
            Until(() => bridge.Connected && link.Connected, frame, link);
            link.Dispose();
            link.Dispose(); // twice is fine
            Until(() => !bridge.Connected, frame);
        }

        for (var i = 0; i < 5; i++) OneLink(); // warm-up
        var (threadsBefore, handlesBefore) = Count();
        for (var i = 0; i < 100; i++) OneLink();
        var (threadsAfter, handlesAfter) = Count();

        Assert.True(threadsAfter - threadsBefore < 5,
            $"100 link reconnects left {threadsAfter - threadsBefore} threads behind ({threadsBefore} → {threadsAfter}).");
        Assert.True(handlesAfter - handlesBefore < 30,
            $"100 link reconnects left {handlesAfter - handlesBefore} handles behind ({handlesBefore} → {handlesAfter}).");
    }

    [Fact]
    public void A_closed_app_can_be_started_again_after_its_game_quit_mid_session()
    {
        var title = "relife-" + Guid.NewGuid().ToString("N");
        var pipe = "relife-" + Guid.NewGuid().ToString("N")[..12];
        for (var i = 0; i < 3; i++)
        {
            var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
            {
                Title = title, ConfigsFolder = _folder,
                AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
                ErrorDialog = ErrorDialog.Never,
            });
            var bridge = app.OpenBridge(pipe);
            bridge.CloseWhenGameExits = false;
            var frame = app.Attach(new FakeBackend());
            Fonts.UseBuiltIn();

            var link = LaniakeaLink.Connect(pipe);
            Until(() => bridge.Connected && link.Connected, frame, link);
            link.Dispose(); // the game goes away without saying goodbye first
            Until(() => !bridge.Connected, frame);

            Frame(frame); // the menu keeps drawing without its game
            Assert.True(app.IsRunning);
            Assert.Null(app.Error);
            app.Dispose();
        }
    }

    // ── The real overlay ──────────────────────────────────────────────

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    private const uint GdiObjects = 0, UserObjects = 1;

    private static (int Threads, int Handles, uint Gdi, uint User) CountWithGui()
    {
        var (threads, handles) = Count();
        using var process = Process.GetCurrentProcess();
        return (threads, handles, GetGuiResources(process.Handle, GdiObjects), GetGuiResources(process.Handle, UserObjects));
    }

    private static void RealLife(string title)
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = title,
            AutoSave = false,
            ConfigsPage = false,
            ThemePage = false,
            StartHidden = false,
            ErrorDialog = ErrorDialog.Never,
            MenuKey = Key.F8,
            PanicKey = Key.F9,
        });
        long frames = 0;
        app.Frame += () => Interlocked.Increment(ref frames);
        app.Start();
        Assert.True(DesktopProbe.WaitFor(() => Volatile.Read(ref frames) > 10, 5000), "The overlay drew no frames.");
        Assert.NotEqual(IntPtr.Zero, DesktopProbe.FindWindowByTitle(title, visibleOnly: true));

        app.Stop();
        Assert.True(app.Closed.Wait(TimeSpan.FromSeconds(8)), "The overlay did not close.");
        Assert.Null(app.Error);
        Assert.True(DesktopProbe.WaitFor(() => DesktopProbe.FindWindowByTitle(title, visibleOnly: false) == IntPtr.Zero, 2000),
            "The overlay window still exists after Closed completed.");
        app.Dispose();
    }

    [Fact]
    [Trait(TestCategories.Name, TestCategories.Windows)]
    [Trait(TestCategories.Name, TestCategories.Desktop)]
    public void Starting_and_closing_the_real_overlay_frees_its_window_threads_handles_and_gdi_objects()
    {
        TestCategories.RequireDesktop();
        var title = $"laniakea-leak-{Guid.NewGuid():N}";
        try
        {
            RealLife(title); // warm-up: DX11, the driver's threads, fonts
            RealLife(title);
        }
        catch (Exception error) when (error is InvalidOperationException or COMException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        var before = CountWithGui();
        const int lives = 5;
        for (var i = 0; i < lives; i++) RealLife(title);
        var after = CountWithGui();

        // A window, a swap chain or a font atlas left behind per life shows up as +5 or more.
        Assert.True(after.Threads - before.Threads < 4, $"Threads: {before.Threads} → {after.Threads} after {lives} overlays.");
        Assert.True(after.Handles - before.Handles < 20, $"Handles: {before.Handles} → {after.Handles} after {lives} overlays.");
        Assert.True(after.Gdi <= before.Gdi + 2, $"GDI objects: {before.Gdi} → {after.Gdi} after {lives} overlays.");
        Assert.True(after.User <= before.User + 2, $"USER objects: {before.User} → {after.User} after {lives} overlays.");
    }
}
