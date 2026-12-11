using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Audio;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The draw context, the mouse, panels, sounds and custom icons.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class OverlayToolsTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Volume] public float Volume = 0.5f;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-tools-{Guid.NewGuid():N}");

    public OverlayToolsTests()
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

    private LaniakeaOptions Options(Action<DrawContext>? draw = null) => new()
    {
        Title = "tools-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        ThemePage = true,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        OnDraw = draw,
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void MouseAt(Vector2 at, bool down)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        io.AddMouseButtonEvent(0, down);
    }

    [Fact]
    public void OnDraw_gets_a_context_and_the_mouse_sees_clicks_and_movement()
    {
        var clicks = 0;
        var downs = 0;
        var moved = Vector2.Zero;
        var screen = Vector2.Zero;
        var app = LaniakeaMenu.Create(new Sample(), Options(draw =>
        {
            screen = draw.Screen;
            using (draw.Clip(new Rect(0, 0, 100, 100)))
                draw.Picture("missing.png", new Rect(0, 0, 50, 50));
            draw.Circle(new Vector2(10, 10), 4, draw.Theme.Accent);
            if (Mouse.Clicked()) clicks++;
            if (Mouse.Down()) downs++;
            moved += Mouse.Delta;
        }));
        app.Setup.Context.IsKeyDown = _ => false; // a physical mouse button can be down during the test
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        MouseAt(new Vector2(1500, 900), false);
        Frame(frame);
        MouseAt(new Vector2(1510, 905), true);
        Frame(frame);
        Frame(frame);
        MouseAt(new Vector2(1510, 905), false);
        Frame(frame);
        app.Dispose();

        Assert.Equal(new Vector2(1920, 1080), screen);
        Assert.Equal(1, clicks);
        Assert.Equal(2, downs);
        Assert.Equal(new Vector2(10, 5), moved);
    }

    [Fact]
    public void A_panel_drags_by_its_title_while_the_menu_is_open_and_its_place_is_saved()
    {
        var options = Options();
        var app = LaniakeaMenu.Create(new Sample(), options);
        var drawn = 0;
        var radar = app.Panels.Add("Radar", ui => { drawn++; ui.Text("hi"); }, new Vector2(1500, 100), new Vector2(200, 150));
        Assert.Throws<ArgumentException>(() => app.Panels.Add("radar", _ => { }));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        MouseAt(new Vector2(1550, 110), false);
        Frame(frame);
        MouseAt(new Vector2(1550, 110), true);
        Frame(frame);
        MouseAt(new Vector2(1600, 150), true);
        Frame(frame);
        MouseAt(new Vector2(1600, 150), false);
        Frame(frame);
        Assert.Equal(new Vector2(1550, 140), radar.Position);
        Assert.True(drawn >= 4);

        radar.Locked = true;
        MouseAt(new Vector2(1600, 150), true);
        Frame(frame);
        MouseAt(new Vector2(1700, 300), true);
        Frame(frame);
        MouseAt(new Vector2(1700, 300), false);
        Frame(frame);
        Assert.Equal(new Vector2(1550, 140), radar.Position);
        app.Dispose();

        var again = LaniakeaMenu.Create(new Sample(), options);
        again.Attach(new FakeBackend());
        var back = again.Panels.Add("Radar", _ => { });
        Assert.Equal(new Vector2(1550, 140), back.Position);
        Assert.True(back.Locked);
        again.Dispose();
    }

    [Fact]
    public void A_closed_menu_hides_panels_unless_asked_and_click_through_panels_never_take_the_mouse()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        int hud = 0, menuOnly = 0;
        var shown = app.Panels.Add("Hud", _ => hud++, new Vector2(100, 600));
        shown.ShowsWhenClosed = true;
        app.Panels.Add("Tools", _ => menuOnly++, new Vector2(400, 600));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Visible = false;
        MouseAt(new Vector2(150, 650), false);
        Frame(frame);
        Frame(frame);
        Assert.Equal(2, hud);
        Assert.Equal(0, menuOnly);
        Assert.False(ImGui.GetIO().WantCaptureMouse);

        shown.ClickThrough = false;
        Frame(frame);
        Frame(frame);
        Assert.True(ImGui.GetIO().WantCaptureMouse);
        app.Panels.Remove("Hud");
        Assert.Equal(["Tools"], app.Panels.Names);
        app.Dispose();
    }

    [Fact]
    public void Panels_allocate_nothing_a_frame()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var on = false;
        app.Panels.Add("Hud", ui => { ui.Text("Speed"); ui.Toggle("On", ref on); }, new Vector2(100, 600)).ShowsWhenClosed = true;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        for (var i = 0; i < 300; i++) Frame(frame);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++) Frame(frame);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 60;
        app.Dispose();
        Assert.Equal(0, bytes);
    }

    private sealed class FakeOutput : ISoundOutput
    {
        public readonly List<(short First, int Count, int Channels, int Rate)> Started = [];
        public int Stops;

        public void Start(short[] samples, int channels, int rate, float gain) => Started.Add(((short)(samples[0] * gain), samples.Length, channels, rate));

        public void Collect() { }

        public void StopAll() => Stops++;
    }

    private static byte[] Wav(int bits, int format, params int[] samples)
    {
        var width = bits / 8;
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + samples.Length * width); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)format); w.Write((short)1); w.Write(22050);
        w.Write(22050 * width); w.Write((short)width); w.Write((short)bits);
        w.Write("data"u8); w.Write(samples.Length * width);
        foreach (var s in samples)
        {
            if (format == 3) w.Write(s / 32768f);
            else if (bits == 8) w.Write((byte)(s / 256 + 128));
            else w.Write((short)s);
        }
        w.Flush();
        return stream.ToArray();
    }

    [Fact]
    public void WAV_files_decode_in_every_common_format()
    {
        Assert.Equal(16384, SoundDecoder.Decode(Wav(16, 1, 16384, -100)).Samples[0]);
        Assert.Equal(16384, SoundDecoder.Decode(Wav(8, 1, 16384)).Samples[0]);
        Assert.InRange(SoundDecoder.Decode(Wav(32, 3, 16384)).Samples[0], 16380, 16384);
        var clip = SoundDecoder.Decode(Wav(16, 1, 1, 2, 3, 4));
        Assert.Equal((1, 22050, 4), (clip.Channels, clip.Rate, clip.Samples.Length));
        Assert.Throws<InvalidDataException>(() => SoundDecoder.Decode("not a sound"u8.ToArray()));
    }

    [Fact]
    public void Sounds_play_in_the_background_at_volume_times_master_and_a_bad_file_is_reported_once()
    {
        var path = Path.Combine(_folder, "hit.wav");
        File.WriteAllBytes(path, Wav(16, 1, 20000, 0, 0));
        var output = new FakeOutput();
        var failures = new List<string>();
        var player = new SoundPlayer { Output = output, Failed = failures.Add };

        player.Play(path, 1f);
        player.Master = 0.5f;
        player.Play(path, 0.5f);
        player.Master = 0f;
        player.Play(path, 1f);
        player.Play(Path.Combine(_folder, "missing.wav"), 1f);
        player.Play(Path.Combine(_folder, "missing.wav"), 1f);
        player.StopAll();
        Assert.True(player.Flush(TimeSpan.FromSeconds(5)));

        Assert.Equal([(20000, 3, 1, 22050), (5000, 3, 1, 22050)], output.Started);
        Assert.Single(failures);
        Assert.Equal(1, output.Stops);
    }

    [Fact]
    public void A_sound_file_that_appears_after_a_failed_play_is_played_then()
    {
        var path = Path.Combine(_folder, "late.wav");
        var output = new FakeOutput();
        var failures = new List<string>();
        var player = new SoundPlayer { Output = output, Failed = failures.Add };

        player.Play(path, 1f);
        Assert.True(player.Flush(TimeSpan.FromSeconds(5)));
        File.WriteAllBytes(path, Wav(16, 1, 20000, 0, 0));
        player.Play(path, 1f);
        Assert.True(player.Flush(TimeSpan.FromSeconds(5)));

        Assert.Single(failures);
        Assert.Single(output.Started);
    }

    [Fact]
    public void A_volume_row_sets_the_master_volume_when_loaded()
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{"settings":{"Volume":0.25}}""");
        var app = LaniakeaMenu.Create(new Sample(), options);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Assert.Equal(0.25f, Sound.Master);
        app.Set(s => s.Volume = 3f);
        Frame(frame);
        Assert.Equal(1f, Sound.Master);
        Assert.Equal(1f, app.Settings.Volume);
        app.Dispose();
    }

    [Fact]
    public void Custom_icons_draw_by_name_and_pages_fall_back_to_their_icon()
    {
        CustomIcons.Add("skull", Path.Combine(_folder, "skull.png"));
        Assert.True(CustomIcons.Has("SKULL"));
        var app = LaniakeaMenu.Create(new Sample(), Options());
        app.Pages.Add("Kills", _ => { }, Icon.Bolt, iconName: "skull");
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Kills");
        Frame(frame);
        ImGui.NewFrame();
        var painter = new Painter(ImGui.GetBackgroundDrawList());
        Assert.False(painter.Icon("skull", new Rect(0, 0, 16, 16), Vector4.One)); // the file isn't there
        Assert.False(painter.Icon("nothing", new Rect(0, 0, 16, 16), Vector4.One));
        ImGui.Render();
        CustomIcons.Remove("skull");
        Assert.False(CustomIcons.Has("skull"));
        app.Dispose();
    }

    [Fact]
    public void The_watermark_and_notifications_save_where_they_were_dragged()
    {
        var options = Options();
        var app = LaniakeaMenu.Create(new Sample(), options);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Config.FromCode("{\"settings\":{}}");
        var setup = app.Setup;
        setup.Pages!.NotificationCorner = ScreenCorner.Custom; // only Custom shows the box to drag
        Frame(frame);
        var file = app.SettingsStore;
        var notices = file.Values.Get("panel.Notifications", default(Laniakea.Panels.PanelState));
        var corner = Laniakea.Host.Notifications.CornerAnchor(new Vector2(1920, 1080));
        var box = Laniakea.Host.Notifications.Placeholder(corner, new Vector2(1920, 1080));
        MouseAt(box.Center, false);
        Frame(frame);
        MouseAt(box.Center, true);
        Frame(frame);
        MouseAt(box.Center - new Vector2(300, 200), true);
        Frame(frame);
        MouseAt(box.Center - new Vector2(300, 200), false);
        Frame(frame);
        app.Dispose();

        Assert.True(notices.Value.Moved);
        Assert.Equal(corner - new Vector2(300, 200), new Vector2(notices.Value.X, notices.Value.Y));
        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["values"]!["panel.Notifications"]!;
        Assert.True(saved["Moved"]!.GetValue<bool>());
    }
}
