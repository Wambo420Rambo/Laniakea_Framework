using System.Numerics;
using ImGuiNET;
using Laniakea.Bridge;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// A config loaded while the menu runs and a game is connected: the settings,
/// the change events, the change tracker, undo and the game side all end up
/// agreeing, and nothing keeps reporting changes afterwards.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class RuntimeConfigTests : IDisposable
{
    public enum Quality { Low, Medium, High }

    public sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 180)] public float Fov = 42;
        [Dropdown] public Quality Quality = Quality.Medium;
        [Text] public string Name = "default";
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-runtime-config-{Guid.NewGuid():N}");
    private readonly string _pipe = "cfg-" + Guid.NewGuid().ToString("N")[..12];

    public RuntimeConfigTests()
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

    private static void Until(Func<bool> condition, LaniakeaFrame frame, LaniakeaLink link)
    {
        var deadline = Environment.TickCount64 + 5000;
        while (!condition())
        {
            Frame(frame);
            link.Poll();
            Assert.True(Environment.TickCount64 < deadline, "Timed out.");
            Thread.Sleep(5);
        }
    }

    // The way the menu itself reports a user's edit: change the value, then let the tracker see it.
    private static void UserEdit(LaniakeaApp<Sample> app, Action<Sample> edit)
    {
        edit(app.Settings);
        app.Setup.Changes.CheckAndSettle(ChangeReason.User);
    }

    [Fact]
    public void A_config_loaded_while_running_reaches_the_settings_the_events_the_tracker_and_the_game_once()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "runtime-config-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder, ConfigsPage = true,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            ErrorDialog = ErrorDialog.Never,
        });
        var bridge = app.OpenBridge(_pipe);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        using var link = LaniakeaLink.Connect(_pipe);
        Until(() => bridge.Connected && link.Connected, frame, link);

        // The config the user will come back to.
        UserEdit(app, s => { s.On = true; s.Fov = 10; s.Quality = Quality.High; s.Name = "legit"; });
        Frame(frame);
        var saved = app.Config.ToCode();

        // The user plays with other values, and the game sees them.
        UserEdit(app, s => { s.On = false; s.Fov = 99; s.Quality = Quality.Low; s.Name = "rage"; });
        Until(() => Math.Abs(link.Get("Fov", -1f) - 99) < 0.001f && link.Get("Name", "") == "rage", frame, link);
        var undoBefore = app.Setup.Changes.History.Count;

        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        var result = app.Config.FromCode(saved); // applied between frames, like the Configs page's Import
        Assert.True(result.Applied, result.Problem);
        Assert.Equal("Queued", result.ToString());
        Until(() => Math.Abs(link.Get("Fov", -1f) - 10) < 0.001f && link.Get("Name", "") == "legit", frame, link);
        for (var i = 0; i < 30; i++) { Frame(frame); link.Poll(); } // and a while longer: nothing may echo back

        Assert.Equal("Applied", result.ToString());
        // The settings object holds the config.
        Assert.True(app.Settings.On);
        Assert.Equal(10f, app.Settings.Fov);
        Assert.Equal(Quality.High, app.Settings.Quality);
        Assert.Equal("legit", app.Settings.Name);

        // Every row that changed was reported exactly once, as a config load.
        Assert.Equal(["Fov", "Name", "On", "Quality"], changes.Select(change => change.Name).Order());
        Assert.All(changes, change => Assert.Equal(ChangeReason.Config, change.Reason));
        Assert.Equal(99f, Assert.IsType<float>(changes.Single(change => change.Name == "Fov").OldValue));

        // The game side agrees with the menu, value for value.
        Assert.True(link.Get("On", false));
        Assert.Equal("High", link.Get("Quality"));

        // The tracker took the loaded values as its new baseline: a full check finds no phantom user edit.
        Assert.Empty(app.Setup.Changes.CheckAndSettle(ChangeReason.User));
        // An import is one reversible action, even with multiple fields.
        Assert.Equal(undoBefore + 1, app.Setup.Changes.History.Count);
        // And the code of the running menu is the code that was loaded: nothing was lost or clamped.
        Assert.Equal(saved, app.Config.ToCode());
        Assert.Null(app.Error);
    }

    [Fact]
    public void A_bad_config_loaded_while_running_changes_nothing_and_the_menu_keeps_drawing()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "runtime-bad-config-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder, ConfigsPage = true,
            AutoSave = false,
            ErrorDialog = ErrorDialog.Never,
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        UserEdit(app, s => s.Fov = 77);

        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var code = app.Config.ToCode();
        foreach (var bad in new[] { "", "CFG1-nope", code[..(code.Length / 2)], code + "x", "{\"settings\":{\"Fov\":\"not a number\"}" })
        {
            var result = app.Config.FromCode(bad);
            Assert.False(result.Applied, $"\"{bad}\" was applied.");
            Frame(frame);
        }

        Assert.Empty(changes);
        Assert.Equal(77f, app.Settings.Fov);
        Assert.True(app.IsRunning);
        Assert.Null(app.Error);
    }
}
