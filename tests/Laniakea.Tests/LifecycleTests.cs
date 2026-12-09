using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Starting, stopping and the changes that arrive while an app closes.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class LifecycleTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 1000)] public float Fov = 90;
    }

    private sealed class ThrowingBackend : ILaniakeaBackend
    {
        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => IntPtr.Zero;
        public void DestroyTexture(IntPtr texture) { }
        public bool RebuildFonts(Action addFonts) => throw new InvalidOperationException("no device");
        public void Close() { }
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-life-{Guid.NewGuid():N}");

    public LifecycleTests()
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

    private LaniakeaOptions Options(Action? onClose = null) => new()
    {
        Title = "life-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        OnClose = onClose,
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void Bug1_dispose_on_the_render_thread_saves_and_runs_OnClose_at_once()
    {
        var closes = 0;
        var options = Options(() => closes++);
        var app = LaniakeaMenu.Create(new Sample(), options);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        app.Set(s => s.On = true);
        Frame(frame);

        app.Dispose(); // the render thread itself: no later frame will come

        Assert.True(app.Closed.IsCompleted);
        Assert.Equal(1, closes);
        Assert.True(JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!["On"]!.GetValue<bool>());
    }

    [Fact]
    public void Bug2_pictures_are_freed_with_the_backend_that_made_them()
    {
        var picture = Path.Combine(_folder, "p.png");
        using (var image = new Image<Rgba32>(4, 4, new Rgba32(255, 0, 0)))
            image.SaveAsPng(picture);

        var backend = new FakeBackend();
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(backend);
        Assert.True(Textures.TryGet(picture, out var handle, out _));
        Assert.Single(backend.Created);

        app.Dispose();

        Assert.Equal([handle], backend.Destroyed);
        Assert.False(Textures.TryGet(picture, out _, out _)); // nothing left pointing at the closed backend
        Assert.False(frame.IsRunning);
    }

    [Fact]
    public void Bug3_the_first_snapshot_is_taken_before_any_frame()
    {
        var app = LaniakeaMenu.Create(new Sample { On = true }, Options());
        var frame = app.Attach(new FakeBackend());

        var mine = app.Snapshot();
        Sample? other = null;
        var reader = new Thread(() => other = app.Snapshot());
        reader.Start();
        reader.Join();

        Assert.Same(mine, other);
        Assert.True(mine.On);
        app.Dispose();
        Assert.False(frame.IsRunning);
    }

    [Fact]
    public void Bug4_a_failed_attach_leaves_the_app_ready_to_start_again()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());

        Assert.Throws<InvalidOperationException>(() => app.Attach(new ThrowingBackend()));
        Assert.False(app.IsRunning);
        Assert.False(app.Closed.IsCompleted);

        var frame = app.Attach(new FakeBackend()); // same title: the single-instance lock was given back
        Assert.True(frame.IsRunning);
        app.Dispose();
        Assert.True(app.Closed.IsCompleted);
    }

    [Fact]
    public void A_closed_app_can_be_followed_by_a_new_one_with_the_same_title()
    {
        var options = Options();
        var first = LaniakeaMenu.Create(new Sample(), options);
        first.Attach(new FakeBackend());
        first.Dispose();

        var second = LaniakeaMenu.Create(new Sample(), options);
        var frame = second.Attach(new FakeBackend());
        Assert.True(frame.IsRunning);
        second.Dispose();
    }

    [Fact]
    public void Stop_before_start_does_not_close_the_menu_on_its_first_frame()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        app.Stop();
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);
        Assert.Equal(0, backend.Closes);
        Assert.True(app.IsRunning);

        app.Stop(); // while running it still closes
        Frame(frame);
        Assert.Equal(1, backend.Closes);
        app.Dispose();
    }

    [Fact]
    public void A_second_menu_in_the_same_process_is_refused_until_the_first_closes()
    {
        var first = LaniakeaMenu.Create(new Sample(), Options());
        first.Attach(new FakeBackend());
        var second = LaniakeaMenu.Create(new Sample(), Options());
        var error = Assert.Throws<InvalidOperationException>(() => second.Attach(new FakeBackend()));
        Assert.Contains("one menu per process", error.Message);
        Assert.False(second.IsRunning);

        first.Dispose();
        second.Attach(new FakeBackend()); // free again
        Assert.True(second.IsRunning);
        second.Dispose();
    }

    [Fact]
    public void A_set_that_arrives_while_the_app_closes_is_applied_and_saved()
    {
        LaniakeaApp<Sample>? app = null;
        var options = Options(onClose: () =>
        {
            // OnClose runs after the final drain and save: this Set is late.
            var worker = new Thread(() => app!.Set(s => s.Fov, 5f));
            worker.Start();
            worker.Join();
        });
        app = LaniakeaMenu.Create(new Sample(), options);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        app.Dispose();

        Assert.Equal(5f, app.Settings.Fov);
        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!["Fov"]!.GetValue<float>();
        Assert.Equal(5f, saved);
    }

    [Fact]
    public void A_late_set_waits_for_the_final_save_instead_of_running_beside_it()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        app.Dispose();

        var holding = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            lock (app.Lifecycle.LateGate) // stands in for Finish draining and saving
            {
                holding.Set();
                release.Wait();
            }
        });
        holder.Start();
        holding.Wait(TestContext.Current.CancellationToken);
        var setter = new Thread(() => app.Set(s => s.Fov, 7f));
        setter.Start();
        Assert.False(setter.Join(200)); // blocked behind the save
        Assert.Equal(90f, app.Settings.Fov);
        release.Set();
        Assert.True(setter.Join(5000));
        holder.Join();
        Assert.Equal(7f, app.Settings.Fov);
    }

    [Fact]
    public void A_change_that_waits_for_another_thread_setting_a_value_does_not_hang_the_close()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        bool? gateFree = null;
        var joined = false;
        app.Set(_ =>
        {
            // Inside the final drain: a worker that calls Set must get through.
            var worker = new Thread(() =>
            {
                gateFree = Monitor.TryEnter(app.Lifecycle.LateGate, 0);
                if (gateFree == true) Monitor.Exit(app.Lifecycle.LateGate);
                app.Set(s => s.Fov = 5);
            });
            worker.Start();
            joined = worker.Join(TimeSpan.FromSeconds(10));
        });

        app.Dispose(); // on the menu's thread (Attach): closes and drains right here
        Assert.True(joined, "The worker's Set hung.");
        Assert.True(gateFree);
        Assert.Equal(5f, app.Settings.Fov);
        Assert.Contains("\"Fov\": 5", File.ReadAllText(Path.Combine(_folder, "s.json")));
    }

    [Fact]
    public void The_lifecycle_moves_created_running_closed_and_back_on_a_failed_start()
    {
        var owner = new object();
        var life = new AppLifecycle(owner, "life-" + Guid.NewGuid().ToString("N"));
        Assert.True(life.IsCreated);
        Assert.False(life.TryQueue(() => { })); // not running: the caller runs it

        life.Begin();
        Assert.True(life.IsRunning);
        Assert.Throws<InvalidOperationException>(life.Begin);
        life.Abandon();
        Assert.True(life.IsCreated);

        life.Begin();
        var ran = new List<int>();
        Assert.True(life.TryQueue(() => ran.Add(1)));
        Assert.True(life.TryQueue(() => throw new InvalidOperationException("bad")));
        Assert.True(life.TryQueue(() => ran.Add(2)));
        var faults = new List<Exception>();
        life.Drain(faults.Add);
        Assert.Equal([1, 2], ran);
        Assert.Single(faults);
        Assert.True(life.Drained);
        Assert.False(life.TryQueue(() => { })); // drained: the caller runs it

        Assert.False(life.Completion.IsCompleted);
        life.Close();
        Assert.True(life.IsClosed);
        Assert.True(life.Completion.IsCompleted);
        Assert.Throws<InvalidOperationException>(life.Begin); // closed for good
    }

    [Fact]
    public void A_dropdown_on_an_int_saves_the_option_text_and_still_reads_an_index()
    {
        var control = new DropdownControl(["Closest", "Lowest health", "Crosshair"]);
        Assert.Equal("Lowest health", control.ToJson(1)!.GetValue<string>());

        var value = 0;
        Assert.True(control.FromJson(JsonValue.Create("crosshair"), ref value));
        Assert.Equal(2, value);
        Assert.True(control.FromJson(JsonValue.Create(1), ref value)); // old files saved the index
        Assert.Equal(1, value);
        Assert.False(control.FromJson(JsonValue.Create("Gone"), ref value));
        Assert.Equal(1, value);
    }
}
