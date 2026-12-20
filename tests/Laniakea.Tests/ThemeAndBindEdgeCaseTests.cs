using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Tests;

// Theme files, the colour editor and binds.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ThemeAndBindEdgeCaseTests : IDisposable
{
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-auditinput-{Guid.NewGuid():N}");
    private string FilePath => Path.Combine(_folder, "s.json");

    public ThemeAndBindEdgeCaseTests()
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

    private static Theme Read(string text, List<string> problems)
    {
        ThemeJson.ReadHeader(text, "x", out var json, out _);
        return ThemeJson.Apply(Themes.Dark, json!, text, problems)!;
    }

    private static void AssertTintsFollow(Theme theme)
    {
        var expected = ThemeLook.WithAccent(Themes.Dark, theme.Accent);
        Assert.Equal(expected.Accent2, theme.Accent2);
        Assert.Equal(expected.AccentTint, theme.AccentTint);
        Assert.Equal(expected.AccentLine, theme.AccentLine);
        Assert.Equal(expected.AccentGlow, theme.AccentGlow);
    }

    // N15: "accent" in any case recolours the tints, like "Accent".
    [Theory]
    [InlineData("accent")]
    [InlineData("ACCENT")]
    [InlineData("Accent")]
    public void An_accent_in_any_case_recolours_its_tints(string key)
    {
        var problems = new List<string>();
        var theme = Read($$"""{ "name": "Blue", "{{key}}": "#33AAFF" }""", problems);
        Assert.Empty(problems);
        Assert.NotEqual(Themes.Dark.Accent, theme.Accent);
        AssertTintsFollow(theme);
    }

    // N15: two spellings of the accent: reported, and the last one wins with its tints.
    [Fact]
    public void Two_spellings_of_the_accent_are_reported_and_the_last_wins()
    {
        var problems = new List<string>();
        var theme = Read("""{ "name": "Blue", "Accent": "#FF0000", "accent": "#33AAFF" }""", problems);
        Assert.Contains(problems, p => p.Contains("more than once"));
        Assert.Equal(ThemeLook.WithAccent(Themes.Dark, theme.Accent).Accent, theme.Accent);
        Assert.True(theme.Accent.Z > theme.Accent.X, "the last accent (#33AAFF) wins");
        AssertTintsFollow(theme);
    }

    // Review V2: "Undo changes" puts back the accent the editor started from, too.
    [Fact]
    public void Undo_in_the_colour_editor_puts_back_the_accent()
    {
        var options = new LaniakeaOptions { ThemesFolder = Path.Combine(AppContext.BaseDirectory, "SampleThemes"), ConfigsFolder = _folder, ThemePage = true };
        var setup = Laniakea.Builtin.MenuSetup.Build(new global::Settings(), options);
        var pages = setup.Pages!;
        var skin = setup.Skin;
        var green = Theme.Rgb(0x00FF00);
        pages.Accent = green;
        pages.Apply(skin);
        var accent = ThemeTokens.Colours.Single(p => p.Name == nameof(Theme.Accent));
        var theme = ThemeEditor.Edit(pages, ThemeEditor.Start(pages), accent, Theme.Rgb(0xFF0000));
        ThemeEditor.Edit(pages, theme, accent, Theme.Rgb(0x0000FF)); // a second edit keeps the first start
        ThemeEditor.Undo(pages);
        pages.Apply(skin);
        Assert.Null(pages.EditedTheme);
        Assert.Equal(green, pages.Accent);
        Assert.Equal(green with { W = 1f }, skin.Theme.Accent with { W = 1f });
        ThemeEditor.Undo(pages); // nothing edited: nothing changes
        Assert.Equal(green, pages.Accent);
    }

    // N16: the editor starts on the accent the menu shows, and an edited accent stays.
    [Fact]
    public void An_accent_edited_in_the_colour_editor_is_the_one_drawn()
    {
        var options = new LaniakeaOptions { ThemesFolder = Path.Combine(AppContext.BaseDirectory, "SampleThemes"), ConfigsFolder = _folder, ThemePage = true };
        var setup = Laniakea.Builtin.MenuSetup.Build(new global::Settings(), options);
        var pages = setup.Pages!;
        var skin = setup.Skin;
        pages.Apply(skin);
        pages.Accent = Theme.Rgb(0x00FF00);
        pages.Apply(skin);

        var start = ThemeEditor.Start(pages);
        Assert.Equal(skin.Theme.Accent, start.Accent);
        Assert.Equal(skin.Theme.Accent2, start.Accent2);

        var red = Theme.Rgb(0xFF0000);
        var accent = ThemeTokens.Colours.Single(p => p.Name == nameof(Theme.Accent));
        ThemeEditor.Edit(pages, start, accent, red);
        pages.Apply(skin);
        Assert.Equal(red, skin.Theme.Accent);
        Assert.Equal(ThemeLook.WithAccent(pages.Picked, red).Accent2, skin.Theme.Accent2);

        var ink = ThemeTokens.Colours.Single(p => p.Name == nameof(Theme.Ink));
        ThemeEditor.Edit(pages, pages.EditedTheme!, ink, Theme.Rgb(0x123456));
        pages.Apply(skin);
        Assert.Equal(red, skin.Theme.Accent); // another colour's edit keeps the edited accent
        Assert.Equal(Theme.Rgb(0x123456), skin.Theme.Ink);
    }

    // N17: a toggled bind whose key is cleared is off, and stays off when a key comes back.
    [Fact]
    public void A_toggled_bind_turns_off_when_its_key_is_cleared()
    {
        var bind = new Bind(Key.F, BindMode.Toggle);
        bind.Tick(true);
        bind.Tick(false);
        Assert.True(bind.IsActive);
        bind.Key = Key.None;
        Assert.False(bind.IsActive);
        bind.Tick(false);
        bind.Key = Key.F;
        Assert.False(bind.IsActive);
    }

    public sealed class KeySettings
    {
        [Keybind] public Bind K = new(Key.F);
    }

    public sealed class BindItem
    {
        [Keybind] public Bind K = new(Key.F);
        [ListOf(typeof(KeySettings))] public List<KeySettings> Inner = [];
    }

    public sealed class BindList
    {
        [ListOf(typeof(BindItem))] public List<BindItem> Items = [];
    }

    // Review V6: the menu key can't reach a bind inside a list item (or a list inside it) either.
    [Fact]
    public void The_menu_key_never_becomes_the_key_of_a_bind_in_a_list()
    {
        File.WriteAllText(FilePath, """{"settings":{"Items":[{"K":{"Key":"Insert","Mode":"Hold"},"Inner":[{"K":{"Key":"Insert","Mode":"Toggle"}}]}]}}""");
        var settings = new BindList();
        using var app = App(settings);
        app.Attach(new FakeBackend()); // the settings file loads here
        var item = Assert.Single(settings.Items);
        Assert.Equal(Key.None, item.K.Key);
        Assert.Equal((Key.None, BindMode.Toggle), (item.Inner[0].K.Key, item.Inner[0].K.Mode));
    }

    private LaniakeaApp<T> App<T>(T settings) where T : class => LaniakeaMenu.Create(settings, new LaniakeaOptions
    {
        Title = "auditinput-" + Guid.NewGuid().ToString("N"),
        ConfigsPage = false,
        ThemePage = false,
        ErrorDialog = ErrorDialog.Never,
        AutoSave = true, SettingsFile = FilePath,
    });

    // N28: the menu key can't reach a bind through the settings file, Set or a config code.
    [Fact]
    public void The_menu_key_never_becomes_a_binds_key()
    {
        File.WriteAllText(FilePath, """{"settings":{"K":{"Key":"Insert","Mode":"Hold"}}}""");
        var settings = new KeySettings();
        using var app = App(settings);
        app.Attach(new FakeBackend()); // the settings file loads here
        Assert.Equal(Key.None, settings.K.Key);

        app.Set(s => s.K, new Bind(Key.Insert, BindMode.Hold));
        Assert.Equal(Key.None, settings.K.Key);

        var sharing = app.Setup.Sharing;
        sharing.Apply(sharing.Prepare(JsonNode.Parse("""{"K":{"Key":"Insert","Mode":"Toggle"}}""")!.AsObject()));
        Assert.Equal((Key.None, BindMode.Toggle), (settings.K.Key, settings.K.Mode));
    }

    // N28: a bind that still carries a reserved key (a list item's) is never active.
    [Fact]
    public void A_bind_on_a_reserved_key_is_never_active()
    {
        var owner = new Host.LaniakeaContext { IsKeyDown = key => key == Key.Insert };
        owner.ReserveKeys(Key.Insert, Key.End);
        var hold = new Bind(Key.Insert, BindMode.Hold) { Owner = owner };
        Assert.False(hold.IsActive);
        var toggle = new Bind(Key.Insert, BindMode.Toggle) { Owner = owner };
        toggle.Tick(true);
        Assert.False(toggle.IsActive);
    }
}
