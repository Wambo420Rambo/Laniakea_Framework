using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>menu.Set(s => s.X, value): one setting, checked alone.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class SetFastTests : IDisposable
{
    public sealed class Aim
    {
        [Toggle] public bool Smooth;
    }

    public sealed class Settings
    {
        [Slider(0, 180)] public float Fov = 90;
        [Toggle] public bool Other;
        [Section("Aim")] public Aim Aim = new();
        public int NotARow;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-setfast-{Guid.NewGuid():N}");

    public SetFastTests()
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

    private (LaniakeaApp<Settings>, LaniakeaFrame, Settings) Start()
    {
        var settings = new Settings();
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "setfast-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        return (app, frame, settings);
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void One_setting_changes_is_reported_and_kept_in_range()
    {
        var (app, frame, settings) = Start();
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        app.Set(s => s.Fov, 500f);
        Frame(frame);
        Assert.Equal(180f, settings.Fov);
        var change = Assert.Single(changes);
        Assert.Equal(("Fov", ChangeReason.Code), (change.Name, change.Reason));

        app.Set(s => s.Aim.Smooth, true);
        Frame(frame);
        Assert.True(settings.Aim.Smooth);
        Assert.Equal("Aim.Smooth", changes[^1].Name);
        app.Dispose();
    }

    [Fact]
    public void Only_that_setting_is_looked_at()
    {
        var (app, frame, settings) = Start();
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        settings.Other = true; // written directly: not looked at by a targeted Set
        app.Set(s => s.Fov, 10f);
        Frame(frame);
        Assert.Equal(["Fov"], changes.Select(c => c.Name));
        app.Dispose();
    }

    [Fact]
    public void A_member_that_isnt_a_row_is_refused()
    {
        var (app, _, _) = Start();
        Assert.Throws<ArgumentException>(() => app.Set(s => s.NotARow, 3));
        app.Dispose();
    }

    [Fact]
    public void Set_with_a_lambda_every_frame_says_once_in_the_log_to_use_the_cheap_form()
    {
        var (app, frame, _) = Start();
        for (var i = 0; i < 10; i++) app.Set(s => s.Other = !s.Other);
        Frame(frame);
        Assert.DoesNotContain(app.Log.Entries, line => line.Text.Contains("times in a second"));

        // Many calls in one second: one warning, not one per call.
        for (var i = 0; i < 3 * LaniakeaApp<Settings>.SetPerSecondHint; i++) app.Set(s => s.Fov = i % 180);
        Frame(frame);
        var warnings = app.Log.Entries.Where(line => line.Text.Contains("times in a second")).ToList();
        Assert.Single(warnings);
        Assert.Contains("Set(s => s.Name, value)", warnings[0].Text);

        // The cheap form never warns.
        for (var i = 0; i < 3 * LaniakeaApp<Settings>.SetPerSecondHint; i++) app.Set(s => s.Fov, i % 180);
        Frame(frame);
        Assert.Single(app.Log.Entries, line => line.Text.Contains("times in a second"));
        app.Dispose();
    }
}
