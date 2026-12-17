using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The Frame and Closing events, and [SavedAs].</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class LifecycleEventTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 100), SavedAs("old_speed")] public float Speed = 5;
    }

    private sealed class Clash
    {
        [Toggle, SavedAs("x")] public bool A;
        [Toggle, SavedAs("x")] public bool B;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-events-{Guid.NewGuid():N}");

    public LifecycleEventTests()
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

    private LaniakeaOptions Options() => new()
    {
        Title = "events-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void Frame_runs_every_frame_and_a_Set_in_Closing_is_saved()
    {
        var options = Options();
        var app = LaniakeaMenu.Create(new Sample(), options);
        var frames = 0;
        var closing = 0;
        app.Frame += () => frames++;
        app.Closing += () =>
        {
            closing++;
            app.Set(s => s.On = true);
        };
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);
        Frame(frame);
        app.Dispose();

        Assert.Equal(3, frames);
        Assert.Equal(1, closing);
        Assert.True(JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!["On"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Saved_value_changed_just_before_Stop_or_in_Closing_is_saved(bool inClosing)
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{"settings":{},"values":{"volume":20}}""");
        using var app = LaniakeaMenu.Create(new Sample(), options);
        var volume = app.Saved("volume", 0);
        var frame = app.Attach(new FakeBackend());
        Assert.Equal(20, volume.Value);

        if (inClosing) app.Closing += () => volume.Value = 75;
        else volume.Value = 75;
        app.Stop();
        Fonts.UseBuiltIn();
        Frame(frame); // Stop closes before the next frame can report edits.

        Assert.True(app.Closed.IsCompletedSuccessfully);
        Assert.Equal(75, JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["values"]!["volume"]!.GetValue<int>());
    }

    [Fact]
    public void The_log_is_flushed_before_OnClose_so_a_Closing_line_is_already_in_the_file()
    {
        var log = Path.Combine(_folder, "app.log");
        var seen = "";
        var options = new LaniakeaOptions
        {
            Title = "log-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "log-settings.json"),
            LogFile = log,
            OnClose = () => seen = File.Exists(log) ? File.ReadAllText(log) : "",
        };
        var app = LaniakeaMenu.Create(new Sample(), options);
        app.Closing += () => app.Log.Info("last line before OnClose");
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        app.Dispose();

        Assert.Contains("last line before OnClose", seen);
        GC.KeepAlive(frame);
    }

    [Fact]
    public void SavedAs_writes_and_reads_the_saved_name()
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{ "settings": { "old_speed": 42 } }""");
        var settings = new Sample();
        var app = LaniakeaMenu.Create(settings, options);
        var frame = app.Attach(new FakeBackend());
        Assert.Equal(42f, settings.Speed);
        app.Set(s => s.Speed = 7);
        app.Dispose();

        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!.AsObject();
        Assert.Equal(7f, saved["old_speed"]!.GetValue<float>());
        Assert.False(saved.ContainsKey("Speed"));
        GC.KeepAlive(frame);
    }

    [Fact]
    public void SavedAs_still_reads_the_member_name_from_an_older_file()
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{ "settings": { "Speed": 12 } }""");
        var settings = new Sample();
        using var app = LaniakeaMenu.Create(settings, options);
        app.Attach(new FakeBackend());
        Assert.Equal(12f, settings.Speed);
    }

    [Fact]
    public void Two_settings_saved_under_one_name_are_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new Clash(), Options()));
        Assert.Contains("\"x\"", error.Message);
    }
}
