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

    [Fact]
    public void Dispose_in_Loaded_queues_close_without_waiting_for_a_thread_that_has_not_started()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var frames = 0;
        app.Frame += () => frames++;
        app.Loaded += app.Dispose;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Assert.True(app.Closed.IsCompleted);
        Assert.NotSame(app.Setup.Context, LaniakeaContext.Current);
        Assert.Equal(0, frames);
        Assert.Throws<ObjectDisposedException>(() => app.OpenBridge("after"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_before_start_is_terminal_with_or_without_a_bridge(bool openFirst)
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var bridge = openFirst ? app.OpenBridge($"disposed-{Guid.NewGuid():N}") : null;
        app.Dispose();
        app.Dispose();

        Assert.True(app.Closed.IsCompleted);
        Assert.False(app.IsRunning);
        Assert.Null(app.Bridge);
        if (bridge is not null) Assert.False(bridge.IsAlive);
        Assert.Throws<ObjectDisposedException>(() => app.OpenBridge("after"));
        Assert.Throws<InvalidOperationException>(app.Start);
        Assert.Throws<InvalidOperationException>(() => app.Attach(new FakeBackend()));
        Assert.False(File.Exists(Path.Combine(_folder, "s.json")));
    }

    [Fact]
    public void Attached_startup_rejects_disposal_from_a_nonowner_thread()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var entered = new ManualResetEventSlim();
        Exception? error = null;
        var worker = new Thread(() =>
        {
            entered.Set();
            error = Record.Exception(() => app.Dispose());
        }) { IsBackground = true };
        var completedDuringLoad = false;
        app.Loaded += () =>
        {
            worker.Start();
            if (entered.Wait(TimeSpan.FromSeconds(5)))
                completedDuringLoad = worker.Join(TimeSpan.FromSeconds(1));
        };

        app.Attach(new FakeBackend());
        // Always release the red implementation's worker on the owner thread.
        app.Dispose();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        entered.Dispose();
        Assert.True(completedDuringLoad, "An off-owner Dispose waited for a host frame before Attach returned.");
        Assert.IsType<InvalidOperationException>(error);
    }

    [Fact]
    public void Attached_backend_still_closes_when_resource_release_throws()
    {
        var backend = new FakeBackend();
        var finished = 0;
        var shutdown = new ClosingBackend(backend, () => { }, () => false,
            () => throw new InvalidOperationException("texture disposal failed"),
            () => finished++);

        Assert.Throws<InvalidOperationException>(shutdown.Close);
        shutdown.Close();
        Assert.Equal(1, backend.Closes);
        Assert.Equal(1, finished);
    }

    private sealed class RollbackBackend(bool failFonts = false) : ILaniakeaBackend
    {
        public readonly List<IntPtr> Destroyed = [];
        public int Closed;
        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => new(5);
        public void DestroyTexture(IntPtr texture)
        {
            Destroyed.Add(texture);
            if (Destroyed.Count == 1) throw new InvalidOperationException("first texture");
        }
        public bool RebuildFonts(Action addFonts) =>
            failFonts ? throw new InvalidOperationException("original font startup") : true;
        public void Close() => Closed++;
    }

    [Fact]
    public void Texture_teardown_attempts_every_handle_and_detaches_after_a_destroy_error()
    {
        var context = new LaniakeaContext();
        context.MakeCurrent();
        var backend = new RollbackBackend();
        try
        {
            Textures.Attach(backend);
            context.Textures.ToRemove.Add(new IntPtr(3));
            context.Textures.Loaded["resident"] = new(new IntPtr(4), Vector2.One, null);
            context.Textures.CachedBytes = 4;
            Assert.Equal("first texture", Assert.Throws<InvalidOperationException>(Textures.ReleaseAll).Message);
            Assert.Equal([new IntPtr(3), new IntPtr(4)], backend.Destroyed);
            Assert.Null(context.Textures.Backend);
            Assert.Empty(context.Textures.ToRemove);
            Assert.Empty(context.Textures.Loaded);
            Assert.Equal(0, context.Textures.CachedBytes);
            Textures.ReleaseAll();
        }
        finally { context.ReleaseCurrent(); }
    }

    [Fact]
    public void Failed_attach_rolls_back_owned_textures_without_closing_the_hosts_backend()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var backend = new RollbackBackend(failFonts: true);
        var path = Path.Combine(_folder, "startup.png");
        using (var picture = new Image<Rgba32>(1, 1)) picture.SaveAsPng(path);
        void LoadPicture()
        {
            Textures.Attach(backend);
            Textures.TryGet(path, out _, out _);
        }
        app.Loaded += LoadPicture;

        var failure = Assert.Throws<InvalidOperationException>(() => app.Attach(backend));
        Assert.Equal("original font startup", failure.Message);
        Assert.Equal([new IntPtr(5)], backend.Destroyed);
        Assert.Empty(app.Setup.Context.Textures.Loaded);
        Assert.Null(app.Setup.Context.Textures.Backend);
        Assert.False(app.IsRunning);
        Assert.Equal(0, backend.Closed);
        app.Loaded -= LoadPicture;
        var retry = new FakeBackend();
        Assert.True(app.Attach(retry).IsRunning);
        app.Dispose();
        Assert.Equal(1, retry.Closes);
    }

    public sealed class ReusedKeys
    {
        [Page("First")][Toggle(Hotkey = Key.F5)] public bool First;
        [Page("Other")][Toggle(Hotkey = Key.F5)] public bool Second;
        [Keybind] public Bind Other = new(Key.F6);
    }

    [Fact]
    public void Shortcut_overview_finds_both_sides_of_conflicts_across_pages_and_clears_after_rebinding()
    {
        using var app = LaniakeaMenu.Create(new ReusedKeys(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var menu = app.Runtime!;
        Assert.Equal(2, menu.Shortcuts.Count(x => x.Conflict));
        app.Setup.Model.AllRows.Single(r => r.Member?.Name == "Second").Hotkey!.Key = Key.F7;
        Frame(frame);
        Assert.DoesNotContain(menu.Shortcuts, x => x.Conflict);
        Assert.Contains(menu.Shortcuts, x => x.Text.Contains("F7"));
    }

    [Fact]
    public void Version_is_published_with_the_snapshot_even_when_read_inside_a_callback()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var before = app.Version;
        var seen = (-1L, 0f);
        app.Changed += _ => seen = (app.Version, app.Snapshot().Fov);
        app.Set(s => s.Fov, 55);
        Frame(frame);
        Assert.Equal((before, 90f), seen);
        Assert.Equal((before + 1, 55f), (app.Version, app.Snapshot().Fov));
    }

    [Fact]
    public void Earlier_exceptions_do_not_silence_frame_button_or_visibility_events()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var delivered = new List<string>();
        static void Fail() => throw new InvalidOperationException("Bad listener");
        app.Frame += Fail;
        app.Frame += () => delivered.Add("frame");
        app.Hidden += Fail;
        app.Hidden += () => delivered.Add("hidden");
        app.ButtonPressed += _ => Fail();
        app.ButtonPressed += p => delivered.Add(p.Name);
        app.Setup.Context.ButtonPressed!(new ButtonPress("Run", "Run"));
        app.Visible = false;
        Frame(frame);
        Assert.Equal(["Run", "frame", "hidden"], delivered);
    }

    [Fact]
    public void Recreating_a_menu_reuses_stable_font_range_storage()
    {
        var first = new Fonts.State { Glyphs = Glyphs.Cyrillic };
        var other = new Fonts.State { Glyphs = Glyphs.Cyrillic | Glyphs.Japanese };
        Assert.Equal(Fonts.MainRanges(first), Fonts.MainRanges(other));
        Assert.NotEqual(Fonts.MainRanges(first), Fonts.MainRanges(new Fonts.State()));
    }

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
    public void Churning_picture_paths_is_bounded_and_eviction_waits_for_the_frame_to_end()
    {
        var picture = Path.Combine(_folder, "sample.png");
        using (var image = new Image<Rgba32>(4, 4)) image.SaveAsPng(picture);
        var backend = new FakeBackend();
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        app.Attach(backend);
        Assert.True(Textures.TryGet(picture, out var first, out _));
        Textures.BeginFrame();
        for (var i = 0; i < Textures.MaxEntries; i++)
            Assert.False(Textures.TryGet(Path.Combine(_folder, i + ".png"), out _, out _));
        Assert.Empty(backend.Destroyed);
        Textures.BeginFrame();
        Assert.Equal(Textures.MaxEntries, app.Setup.Context.Textures.Loaded.Count);
        Assert.Equal(0, app.Setup.Context.Textures.CachedBytes);
        Assert.Equal([first], backend.Destroyed);
        Assert.True(Textures.TryGet(picture, out var next, out _));
        Assert.NotEqual(first, next);
        Assert.Equal(64, app.Setup.Context.Textures.CachedBytes);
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
    public void Dispose_before_start_also_retires_its_audio_player()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var player = app.Setup.Context.Sound;
        var path = Path.Combine(_folder, "not-present.wav");
        try
        {
            player.Preload(path);
            Assert.True(player.Flush(TimeSpan.FromSeconds(5)));
            Assert.True(player.Running);

            app.Dispose();

            Assert.True(app.Closed.IsCompleted);
            Assert.False(player.Running);
            player.Preload(path);
            Assert.False(player.Flush(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            player.Close();
        }
    }

    [Fact]
    public void Late_runtime_look_setters_wait_for_the_final_save()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        app.Dispose();
        var context = app.Setup.Context;

        Func<string, string?> translate = text => "old:" + text;
        AssertChangeWaitsForLateGate(app.Lifecycle.LateGate,
            () => app.Translate = translate,
            () => Assert.Null(context.Translate),
            () => Assert.Same(translate, context.Translate));

        var oldCorner = context.Notices.Corner;
        var newCorner = oldCorner == ScreenCorner.TopLeft ? ScreenCorner.TopRight : ScreenCorner.TopLeft;
        AssertChangeWaitsForLateGate(app.Lifecycle.LateGate,
            () => app.NotificationCorner = newCorner,
            () => Assert.Equal(oldCorner, context.Notices.Corner),
            () => Assert.Equal(newCorner, context.Notices.Corner));

        var oldTheme = app.Setup.Skin.Theme;
        var newTheme = new Theme().WithAccent(Theme.Rgb(0xFF0000));
        AssertChangeWaitsForLateGate(app.Lifecycle.LateGate,
            () => app.Theme = newTheme,
            () =>
            {
                Assert.Same(oldTheme, app.Theme);
                Assert.Same(oldTheme, app.Setup.Skin.Theme);
            },
            () =>
            {
                Assert.Same(newTheme, app.Theme);
                Assert.Same(newTheme, app.Setup.Skin.Theme);
            });

        AssertChangeWaitsForLateGate(app.Lifecycle.LateGate,
            () => app.Pages.Add("Late", _ => { }),
            () => Assert.DoesNotContain("Late", app.Pages.Names),
            () => Assert.Contains("Late", app.Pages.Names));
    }

    private static void AssertChangeWaitsForLateGate(object gate, Action change, Action unchanged, Action changed)
    {
        using var holding = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            lock (gate)
            {
                holding.Set();
                release.Wait();
            }
        }) { IsBackground = true };
        holder.Start();
        Assert.True(holding.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        var worker = new Thread(() => change()) { IsBackground = true };
        worker.Start();
        var blocked = !worker.Join(200);
        if (blocked) unchanged();
        release.Set();
        Assert.True(blocked, "The change ran without waiting for LateGate.");
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        holder.Join();
        changed();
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
