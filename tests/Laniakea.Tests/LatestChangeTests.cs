using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>A setting changed every frame from another thread: one waiting change per setting, the newest wins.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class LatestChangeTests : IDisposable
{
    private sealed class Sample
    {
        [Slider(0, 100_000)] public float Fov = 90;
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-latest-{Guid.NewGuid():N}");
    private LaniakeaApp<Sample>? _app;

    public LatestChangeTests()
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
        _app?.Dispose();
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private (LaniakeaApp<Sample> App, LaniakeaFrame Frame) Running()
    {
        _app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "latest-" + Guid.NewGuid().ToString("N"),
            SingleInstance = false,
            SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var frame = _app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Draw(frame);
        return (_app, frame);
    }

    private static void Draw(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void Ten_thousand_sets_between_two_frames_wait_as_one_and_the_last_value_wins()
    {
        var (app, frame) = Running();
        var fov = app.Setting(s => s.Fov);
        var changes = new List<float>();
        app.Changed += change => { if (change.Name == "Fov") changes.Add((float)change.NewValue!); };

        var worker = new Thread(() =>
        {
            for (var i = 1; i <= 10_000; i++)
            {
                if (i % 3 == 0) app.Set(s => s.Fov, i);
                else if (i % 3 == 1) app.Set("Fov", (float)i);
                else fov.Set(i);
            }
        });
        worker.Start();
        worker.Join();

        Assert.Equal(1, app.PendingChanges);
        Draw(frame);
        Assert.Equal(0, app.PendingChanges);
        Assert.Equal(10_000f, app.Settings.Fov);
        Assert.Equal([10_000f], changes);
    }

    [Fact]
    public void Different_settings_each_keep_their_own_waiting_change()
    {
        var (app, frame) = Running();
        app.Set(s => s.Fov, 5f);
        app.Set(s => s.On, true);
        app.Set(s => s.Fov, 6f);
        Assert.Equal(2, app.PendingChanges);
        // A frame runs queued work for about 4 ms, so a slow first change can leave the other for the next frame.
        for (var i = 0; i < 50 && app.PendingChanges > 0; i++) Draw(frame);
        Assert.Equal(0, app.PendingChanges);
        Assert.Equal(6f, app.Settings.Fov);
        Assert.True(app.Settings.On);
    }

    [Fact]
    public void Before_the_menu_runs_a_set_applies_at_once()
    {
        _app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "latest-" + Guid.NewGuid().ToString("N"),
            SingleInstance = false,
            SettingsFile = Path.Combine(_folder, "s.json"),
        });
        _app.Set(s => s.Fov, 7f);
        Assert.Equal(7f, _app.Settings.Fov);
        Assert.Equal(0, _app.PendingChanges);
    }
}
