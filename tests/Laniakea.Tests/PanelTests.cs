using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Built-in panel names and the FrameWhenClosed layout.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class PanelTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-panels-{Guid.NewGuid():N}");

    public PanelTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData("Watermark")]
    [InlineData("watermark")]
    [InlineData("NOTIFICATIONS")]
    public void Built_in_panel_names_are_reserved_case_insensitively(string name)
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "reserved-" + Guid.NewGuid().ToString("N"),
            StartHidden = true,
            ConfigsPage = false,
            ThemePage = false,
        });
        var error = Assert.Throws<ArgumentException>(() => app.Panels.Add(name, _ => { }));
        Assert.Contains(name, error.Message);
        Assert.Contains("reserved", error.Message);
        app.Panels.Add("Radar", _ => { }); // another name is fine
        app.Dispose();
    }


    [Fact]
    public void Background_setters_never_lose_one_field_of_the_panel_state()
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "stress-" + Guid.NewGuid().ToString("N"),
            StartHidden = true,
            ConfigsPage = false,
            ThemePage = false,
        });
        var panel = app.Panels.Add("Stress", _ => { });
        const int rounds = 5000;

        var threads = new[]
        {
            new Thread(() => { for (var i = 0; i < rounds; i++) panel.Position = new Vector2(i, -i); }),
            new Thread(() => { for (var i = 0; i < rounds; i++) panel.Size = new Vector2(100 + i, 50 + i); }),
            new Thread(() => { for (var i = 0; i < rounds; i++) panel.Locked = i % 2 == 0; }),
            new Thread(() => { for (var i = 0; i < rounds; i++) panel.Visible = i % 2 == 0; }),
        };
        foreach (var thread in threads) thread.Start();
        foreach (var thread in threads) Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "A setter thread stalled.");

        Assert.Equal(new Vector2(rounds - 1, -(rounds - 1)), panel.Position);
        Assert.Equal(new Vector2(100 + rounds - 1, 50 + rounds - 1), panel.Size);
        Assert.False(panel.Locked);      // the last i (4999) is odd
        Assert.False(panel.Visible);
        app.Dispose();
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void FrameWhenClosed_false_hides_the_title_band_without_moving_the_content_at_1080p_or_1440p(int width, int height)
    {
        ImGui.GetIO().DisplaySize = new Vector2(width, height);
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "frame-" + Guid.NewGuid().ToString("N"),
            StartHidden = true,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var cursor = -1f;
        var panel = app.Panels.Add("Radar", ui =>
        {
            cursor = ui.Cursor.Y;
            ui.Text("HUD");
        }, new Vector2(40f, 40f), new Vector2(300f, 150f));
        panel.ShowsWhenClosed = true;
        panel.ShowTitle = true;
        panel.FrameWhenClosed = false;

        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn(); // the app has its own font state
        Frame(frame);
        Frame(frame);
        var closed = cursor;
        Assert.Equal(40f + new Theme().PanelTitleHeight + 6f, closed, 2); // the band isn't drawn, but its space stays

        app.Visible = true;
        Frame(frame);
        Frame(frame);
        Assert.Equal(closed, cursor, 2); // opening the menu brings the band back; the HUD doesn't jump
        app.Dispose();
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }
}
