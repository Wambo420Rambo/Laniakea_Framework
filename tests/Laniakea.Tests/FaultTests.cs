using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Errors in the developer's code are reported and survived, not fatal.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class FaultTests : IDisposable
{
    public sealed class Settings
    {
        [Slider(0, 100)] public float Fov = 50;
        [Toggle] public bool On;
    }

    private sealed class BoomAttribute() : ControlAttribute(0)
    {
        public override Control CreateControl(Type valueType) => throw new InvalidOperationException("constructor bomb");
    }

    private sealed class BadSettings
    {
        [Boom] public bool On;
    }

    public sealed class ThrowingAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : ControlAttribute<ThrowingControl>(line, file);

    public sealed class ThrowingControl : Control<int>
    {
        public override void Draw(ControlContext context, ref int value) { }
        public override bool FromJson(JsonNode json, ref int value) => throw new NotSupportedException("can't read that");
    }

    private sealed class FragileSettings
    {
        [Slider(0, 1000)] public float Fov = 90;
        [Throwing] public int Unreadable = 7;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-faults-{Guid.NewGuid():N}");

    public FaultTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private (LaniakeaApp<Settings> App, LaniakeaFrame Frame, FakeBackend Backend) Start(Action<DrawContext>? onDraw = null, Settings? settings = null)
    {
        var app = LaniakeaMenu.Create(settings ?? new Settings(), new LaniakeaOptions
        {
            Title = "faults-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            OnDraw = onDraw,
        });
        var backend = new FakeBackend();
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        return (app, frame, backend);
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static int Faulted() => LaniakeaContext.Current.Faults.Count;

    [Fact]
    public void A_throwing_OnDraw_is_reported_once_per_burst_and_the_menu_keeps_running()
    {
        var calls = 0;
        var (app, frame, backend) = Start(draw =>
        {
            calls++;
            draw.Painter.PushClip(new Rect(0, 0, 10, 10)); // left open by the error
            throw new NullReferenceException("no player");
        });
        for (var i = 0; i < 5; i++) Frame(frame);

        Assert.Equal(5, calls);
        Assert.Equal(0, backend.Closes);
        Assert.True(app.IsRunning);
        Assert.Equal(5, Faulted());
        Assert.Single(Notifications.Current, text => text.Contains("OnDraw failed: NullReferenceException: no player"));
        Assert.Contains(app.Log.Entries, entry => entry.Details is not null && entry.Text.StartsWith("OnDraw failed"));
        app.Dispose();
    }

    [Fact]
    public void A_throwing_change_handler_doesnt_stop_the_change_or_the_menu()
    {
        var settings = new Settings();
        var (app, frame, backend) = Start(settings: settings);
        var seen = new List<string>();
        app.Changed += change => throw new InvalidOperationException("bad handler");
        app.Changed += change => seen.Add(change.Name);
        Frame(frame);

        app.Set(s => s.Fov, 70f);
        Frame(frame);
        Assert.Equal(70f, settings.Fov);
        Assert.Equal(0, backend.Closes);
        Assert.Contains(Notifications.Current, text => text.Contains("Fov change handler failed"));
        app.Dispose();
    }

    [Fact]
    public void A_throwing_Set_and_Frame_handler_are_survived()
    {
        var (app, frame, backend) = Start();
        app.Frame += () => throw new InvalidOperationException("frame");
        app.Set(_ => throw new InvalidOperationException("set"));
        var later = false;
        app.Set(s => later = true); // queued after the bad one: still runs
        Frame(frame);
        Frame(frame);

        Assert.True(later);
        Assert.Equal(0, backend.Closes);
        Assert.True(app.IsRunning);
        Assert.Contains(app.Log.Entries, entry => entry.Text.StartsWith("Frame handler failed"));
        app.Dispose();
    }

    [Fact]
    public void Throwing_Loaded_and_Closing_handlers_are_logged_survived_and_the_rest_still_run()
    {
        var app = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
        {
            Title = "faults-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var loadedAfter = false;
        var closingAfter = false;
        app.Loaded += () => throw new InvalidOperationException("loaded bomb");
        app.Loaded += () => loadedAfter = true;
        app.Closing += () => throw new InvalidOperationException("closing bomb");
        app.Closing += () => closingAfter = true;

        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        Assert.True(app.IsRunning);
        Assert.True(loadedAfter);
        Assert.Contains(app.Log.Entries, entry => entry.Text.StartsWith("Loaded handler failed"));
        Assert.Contains(Notifications.Current, text => text.Contains("Loaded handler failed"));
        app.Dispose();

        Assert.True(closingAfter);
        Assert.True(app.Closed.IsCompleted);
        Assert.Null(app.Error);
        Assert.Contains(app.Log.Entries, entry => entry.Text.StartsWith("Closing handler failed"));
    }

    [Fact]
    public void A_throwing_control_constructor_is_a_named_startup_failure_and_Run_returns_1()
    {
        var error = Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new BadSettings(), new LaniakeaOptions()));
        Assert.Contains("[Boom] on BadSettings.On", error.Message);
        Assert.Contains("constructor bomb", error.Message);

        var previous = Environment.GetEnvironmentVariable("APP_NO_DIALOGS");
        Environment.SetEnvironmentVariable("APP_NO_DIALOGS", "1");
        try
        {
            var code = LaniakeaMenu.Run(new BadSettings(), new LaniakeaOptions { Title = "bad-start" });
            Assert.Equal(1, code);
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_NO_DIALOGS", previous);
        }

        var log = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Laniakea.Host.ErrorReport.FileName));
        Assert.Contains("constructor bomb", log);
    }

    [Fact]
    public void A_throwing_panel_body_is_survived_and_the_rest_draws()
    {
        var (app, frame, backend) = Start();
        var after = 0;
        app.Panels.Add("Bad", _ => throw new InvalidOperationException("panel"), new Vector2(40, 40), new Vector2(200, 100));
        app.Panels.Add("Good", _ => after++, new Vector2(300, 40), new Vector2(200, 100));
        Frame(frame);
        Frame(frame);

        Assert.True(after >= 2);
        Assert.Equal(0, backend.Closes);
        Assert.Contains(Notifications.Current, text => text.Contains("Panel \"Bad\" failed"));
        app.Dispose();
    }

    [Fact]
    public void A_value_whose_control_throws_an_unexpected_exception_keeps_its_default()
    {
        var settingsFile = Path.Combine(_folder, "fragile.json");
        File.WriteAllText(settingsFile, """{"version":1,"settings":{"Fov":12,"Unreadable":"x"}}""");
        var app = LaniakeaMenu.Create(new FragileSettings(), new LaniakeaOptions
        {
            Title = "faults-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = settingsFile,
        });
        app.Attach(new FakeBackend());
        Assert.Equal(12f, app.Settings.Fov);
        Assert.Equal(7, app.Settings.Unreadable);
        app.Dispose();
    }

    [Theory]
    [InlineData(ErrorDialog.Auto, false, true)]
    [InlineData(ErrorDialog.Auto, true, false)]
    [InlineData(ErrorDialog.Always, true, true)]
    [InlineData(ErrorDialog.Always, false, true)]
    [InlineData(ErrorDialog.Never, false, false)]
    [InlineData(ErrorDialog.Never, true, false)]
    public void The_error_dialog_option_decides_when_a_message_box_shows(ErrorDialog dialog, bool attached, bool shown) =>
        Assert.Equal(shown, ErrorSink.Wants(dialog, attached));

    [Fact]
    public void An_attached_app_shows_no_box_with_auto()
    {
        var (app, _, _) = Start();
        Assert.False(app.Setup.Context.Faults.Errors!.ShowsDialog);
        app.Dispose();
    }

    [Fact]
    public void An_error_that_closes_the_menu_is_reported_as_fatal()
    {
        var reports = new List<LaniakeaError>();
        var app = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
        {
            Title = "faults-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            OnClose = () => throw new InvalidOperationException("boom"),
        });
        app.ErrorReported += reports.Add;
        app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Dispose();

        var report = Assert.Single(reports);
        Assert.True(report.Fatal);
        Assert.Null(report.Where);
        Assert.Equal("boom", report.Exception.Message);
        Assert.Contains("The menu stopped because of an error", report.Message);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, ErrorReport.FileName), report.LogFile);
    }

    [Fact]
    public void An_error_in_your_code_is_reported_once_per_burst_and_the_menu_goes_on()
    {
        var reports = new List<LaniakeaError>();
        var (app, frame, _) = Start();
        app.ErrorReported += reports.Add;
        app.Frame += () => throw new InvalidOperationException("every frame");
        Frame(frame);
        Frame(frame);

        var report = Assert.Single(reports);
        Assert.False(report.Fatal);
        Assert.Equal("Frame handler", report.Where);
        Assert.True(app.IsRunning);
        app.Dispose();
    }

    [Fact]
    public void A_throwing_error_handler_does_not_hide_the_error_or_stop_the_others()
    {
        var reports = new List<LaniakeaError>();
        var app = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
        {
            Title = "faults-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            OnClose = () => throw new InvalidOperationException("boom"),
        });
        app.ErrorReported += _ => throw new InvalidOperationException("handler");
        app.ErrorReported += reports.Add;
        app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Dispose();

        Assert.Single(reports);
        Assert.NotNull(app.Error ?? reports[0].Exception);
    }
}
