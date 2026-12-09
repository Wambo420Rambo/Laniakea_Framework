using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Cards, button styles, accent from code, start hidden, session-only rows.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class PhaseOneTests : IDisposable
{
    private sealed class Cards
    {
        [Section("Actions")]
        [Button("Run it")] public void Run() { }

        [Section("Notes")]
        [Text(Lines = 3)] public string Notes = "";

        [Section("Aim point")]
        [ZonePicker] public Zone Bone = Zone.Head;
    }

    private sealed class Session
    {
        [Toggle] public bool Kept;
        [Toggle, NotSaved] public bool Immortality;
        [Slider(0, 10), NotSaved] public int Speed = 1;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-p1-{Guid.NewGuid():N}");

    public PhaseOneTests()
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

    private LaniakeaOptions Options(bool startHidden = false) => new()
    {
        Title = "p1-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        StartHidden = startHidden,
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void Only_card_filling_controls_share_the_heading_line()
    {
        var setup = Laniakea.Builtin.MenuSetup.Build(new Cards(), new LaniakeaOptions());
        var sections = setup.Model.Pages.SelectMany(p => p.Sections).ToDictionary(s => s.Title);
        Assert.True(Laniakea.Layout.SectionCard.CanFold(sections["Actions"]));   // a wide button sits under the heading
        Assert.True(Laniakea.Layout.SectionCard.CanFold(sections["Notes"]));
        Assert.False(Laniakea.Layout.SectionCard.CanFold(sections["Aim point"])); // the zone picker fills its card
    }

    [Fact]
    public void Buttons_take_a_style_from_the_attribute_and_from_code()
    {
        Assert.Equal(ButtonStyle.Auto, new ButtonAttribute().Style);
        Assert.Equal(ButtonStyle.Danger, new ButtonAttribute("Wipe") { Style = ButtonStyle.Danger }.Style);
        Assert.NotNull(new ButtonAttribute("Save") { Style = ButtonStyle.Success }.CreateControl(typeof(void)));

        var app = LaniakeaMenu.Create(new Session(), Options());
        var clicks = 0;
        app.Panels.Add("P", ui => { if (ui.Button("Save", ButtonStyle.Success)) clicks++; }, new Vector2(40, 40), new Vector2(300, 120)).BringToFront();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var io = ImGui.GetIO();
        io.AddMousePosEvent(70, 86);
        Frame(frame);
        io.AddMouseButtonEvent(0, true);
        Frame(frame);
        io.AddMouseButtonEvent(0, false);
        Frame(frame);
        app.Dispose();
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void WithAccent_recolours_every_accent_tint()
    {
        var red = new Vector4(1f, 0.2f, 0.25f, 1f);
        var theme = Themes.Dark.WithAccent(red);
        Assert.Equal(red, theme.Accent);
        foreach (var tint in new[] { theme.AccentTint, theme.AccentTintStrong, theme.AccentLine, theme.AccentGlow })
            Assert.Equal((red.X, red.Y, red.Z), (tint.X, tint.Y, tint.Z));
        Assert.True(theme.Accent2.Y > red.Y); // the lighter second accent comes from red too
        Assert.Equal(Themes.Dark.Surface, theme.Surface);
    }

    [Fact]
    public void StartHidden_opens_closed_without_a_Hidden_event()
    {
        var app = LaniakeaMenu.Create(new Session(), Options(startHidden: true));
        var events = new List<string>();
        app.Shown += () => events.Add("shown");
        app.Hidden += () => events.Add("hidden");
        Assert.False(app.Visible);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);
        Assert.False(app.Visible);
        Assert.Empty(events);

        app.Visible = true;
        Frame(frame);
        Frame(frame);
        Assert.True(app.Visible);
        Assert.Equal(["shown"], events);
        app.Dispose();
    }

    [Fact]
    public void NotSaved_rows_work_but_never_reach_the_file_configs_or_codes()
    {
        var options = Options();
        var settings = new Session();
        var app = LaniakeaMenu.Create(settings, options);
        var changed = new List<string>();
        app.Changed += change => changed.Add(change.Name);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Set(s => (s.Kept, s.Immortality, s.Speed) = (true, true, 7));
        Frame(frame);
        Frame(frame);
        var code = app.Config.ToCode();
        app.Dispose();

        Assert.Contains(nameof(Session.Immortality), changed);
        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!.AsObject();
        Assert.True(saved.ContainsKey(nameof(Session.Kept)));
        Assert.False(saved.ContainsKey(nameof(Session.Immortality)));
        Assert.False(saved.ContainsKey(nameof(Session.Speed)));

        var back = new Session();
        var again = LaniakeaMenu.Create(back, new LaniakeaOptions { Title = "p1-again", ConfigsFolder = _folder, AutoSave = true, SettingsFile = options.SettingsFile });
        again.Attach(new FakeBackend());
        Assert.True(back.Kept);
        Assert.False(back.Immortality); // every launch starts from the class default
        Assert.Equal(1, back.Speed);
        again.Config.FromCode(code);
        Assert.False(back.Immortality);
        again.Dispose();
    }
}
