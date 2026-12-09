using System.Collections.Concurrent;
using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Many threads change settings and pages while the menu draws.
/// Nothing may throw, be lost or end in a state no thread asked for.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class StressTests : IDisposable
{
    public sealed class Sample
    {
        [Page("Main")]
        [Slider(0, 1000)] public float Fov = 90;
        [Toggle] public bool Esp;
        [Toggle] public bool On;
        [Slider(0, 100)] public int Count;
    }

    private const int Threads = 8;
    private const int PerThread = 400;
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-stress-{Guid.NewGuid():N}");

    public StressTests()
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

    private (LaniakeaApp<Sample> App, LaniakeaFrame Frame, ConcurrentQueue<LaniakeaError> Errors) Running()
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "stress-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            ErrorDialog = ErrorDialog.Never,
        });
        var errors = new ConcurrentQueue<LaniakeaError>();
        app.ErrorReported += errors.Enqueue;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Draw(frame);
        return (app, frame, errors);
    }

    private static void Draw(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    /// <summary>Draws frames on this thread (the menu thread) until the workers are done, then a few more to drain.</summary>
    private static void DrawUntil(LaniakeaFrame frame, Task workers)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!workers.IsCompleted && DateTime.UtcNow < deadline) Draw(frame);
        Assert.True(workers.IsCompleted, "The worker threads didn't finish in 60 s.");
        workers.GetAwaiter().GetResult();
        for (var i = 0; i < 5; i++) Draw(frame);
    }

    [Fact]
    public void Settings_changed_from_many_threads_end_in_a_value_one_of_them_set()
    {
        var (app, frame, errors) = Running();
        using (app)
        {
            var fov = app.Setting(s => s.Fov);
            var seen = 0;
            using var watch = fov.Watch(_ => Interlocked.Increment(ref seen));
            var workers = Task.WhenAll(Enumerable.Range(0, Threads).Select(t => Task.Run(() =>
            {
                for (var i = 0; i < PerThread; i++)
                {
                    float value = t * 100 + i % 100;
                    switch (i % 4)
                    {
                        case 0: fov.Set(value); break;
                        case 1: app.Set(s => s.Fov, value); break;
                        case 2: app.Set("Fov", value); break;
                        default: app.Set(s => { s.Fov = value; s.Count = i % 100; s.Esp = !s.Esp; }); break;
                    }

                    _ = fov.Value;
                }
            })));

            DrawUntil(frame, workers);
            Assert.Empty(errors);
            Assert.InRange(app.Settings.Fov, 0, 1000);
            Assert.Equal(0, app.Settings.Fov % 1);
            Assert.InRange(app.Settings.Count, 0, 100);
            Assert.True(seen > 0);
        }
    }

    [Fact]
    public void Pages_added_and_removed_from_many_threads_stay_consistent()
    {
        var (app, frame, errors) = Running();
        using (app)
        {
            var refused = 0;
            var workers = Task.WhenAll(Enumerable.Range(0, Threads).Select(t => Task.Run(() =>
            {
                for (var i = 0; i < PerThread / 4; i++)
                {
                    var name = $"Page {t}-{i % 5}";
                    try
                    {
                        app.Pages.Add(name, ui => ui.Text(name));
                    }
                    catch (ArgumentException)
                    {
                        Interlocked.Increment(ref refused); // still there from an earlier round
                    }

                    _ = app.Pages.Names.Count;
                    if (i % 2 == 1) app.Pages.Remove(name);
                }
            })));

            DrawUntil(frame, workers);
            Assert.Empty(errors);
            var names = app.Pages.Names;
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    [Fact]
    public void Watches_added_and_disposed_while_values_change_never_fault()
    {
        var (app, frame, errors) = Running();
        using (app)
        {
            var workers = Task.WhenAll(Enumerable.Range(0, Threads).Select(t => Task.Run(() =>
            {
                for (var i = 0; i < PerThread; i++)
                {
                    using var watch = app.Watch(s => s.Count, _ => { });
                    app.Set(s => s.Count, (t + i) % 100);
                }
            })));

            DrawUntil(frame, workers);
            Assert.Empty(errors);
        }
    }

    [Fact]
    public void Set_watch_showpage_and_names_from_a_worker_survive_pages_changing_on_the_render_thread()
    {
        var (app, frame, errors) = Running();
        using (app)
        {
            var thrown = new List<Exception>();
            using var stop = new CancellationTokenSource();
            var worker = new Thread(() =>
            {
                var i = 0;
                while (!stop.IsCancellationRequested)
                {
                    try
                    {
                        app.Set(s => s.Fov, i++ % 1000);
                        app.Set("On", i % 2 == 0);
                        app.Watch(s => s.Fov, _ => { }).Dispose();
                        app.Watch("On", _ => { }).Dispose();
                        app.ShowPage("Main");
                        _ = app.Pages.Names;
                    }
                    catch (Exception error)
                    {
                        lock (thrown) thrown.Add(error);
                    }
                }
            });
            worker.Start();
            for (var i = 0; i < 300; i++)
            {
                app.Pages.Add("Code " + i, _ => { });
                Draw(frame);
                app.Pages.Remove("Code " + i);
                Draw(frame);
            }

            stop.Cancel();
            worker.Join();
            Assert.Empty(errors);
            Assert.Empty(thrown);
        }
    }
}
