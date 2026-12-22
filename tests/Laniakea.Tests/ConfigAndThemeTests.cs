using System.Numerics;
using System.Text.Json.Nodes;
using Laniakea.Builtin;
using Laniakea.Configs;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Tests;

/// <summary>Configs, the Theme page, notifications, typed values and hex codes.</summary>
public sealed class ConfigAndThemeTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool Enabled = true;
        [Slider(0, 180)] public float Fov = 42;
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-configs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private (Sample Settings, ConfigStore Store) NewStore()
    {
        var settings = new Sample();
        var model = MenuModel.Build(settings);
        return (settings, new ConfigStore(() => model.AllRows, _folder));
    }

    [Fact]
    public void Configs_save_list_load_and_delete()
    {
        var (settings, store) = NewStore();
        settings.Fov = 10;
        Assert.Null(store.Save("Legit"));
        settings.Fov = 99;
        Assert.Null(store.Save("Rage"));

        Assert.Equal(["Legit", "Rage"], store.List().Select(c => c.Name).Order());
        Assert.Null(store.Load("Legit"));
        Assert.Equal(10, settings.Fov);

        Assert.Null(store.Delete("Rage"));
        Assert.Equal(["Legit"], store.List().Select(c => c.Name));
    }

    [Fact]
    public void Config_files_write_the_settings_version_and_migrate_an_older_one()
    {
        var settings = new Sample();
        var model = MenuModel.Build(settings);
        var store = new ConfigStore(() => model.AllRows, _folder)
        {
            Version = 3,
            Migrate = (file, from) =>
            {
                if (from < 3 && file["settings"] is JsonObject older) older["Fov"] = 77;
                return file;
            },
        };

        settings.Fov = 21;
        Assert.Null(store.Save("Old"));
        var saved = JsonNode.Parse(File.ReadAllText(Path.Combine(_folder, "Old.json")))!;
        Assert.Equal(3, saved["version"]!.GetValue<int>());
        Assert.Equal(21, saved["settings"]!["Fov"]!.GetValue<float>());

        File.WriteAllText(Path.Combine(_folder, "Old.json"), """{"version":1,"settings":{"Fov":12}}""");
        settings.Fov = 1;
        Assert.Null(store.Load("Old"));
        Assert.Equal(77, settings.Fov);
    }

    [Fact]
    public void Export_and_import_through_text()
    {
        var (settings, store) = NewStore();
        settings.Fov = 77;
        var text = store.Export();
        settings.Fov = 1;

        Assert.Null(store.Apply(text));
        Assert.Equal(77, settings.Fov);
        Assert.NotNull(store.Apply("hello"));
        Assert.NotNull(store.Apply("{\"settings\":{\"Other\":1}}"));
    }

    [Fact]
    public void FromCode_says_whether_it_applied_the_code()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions { Title = "codes-" + Guid.NewGuid().ToString("N") });
        var good = app.Config.FromCode(app.Config.ToCode());
        var bad = app.Config.FromCode("CFG1-nope");
        Assert.True(good.Applied);
        Assert.Null(good.Problem);
        Assert.False(bad.Applied);
        Assert.False(string.IsNullOrEmpty(bad.Problem));
    }

    [Theory]
    [InlineData("  My config!  ", "My config")]
    [InlineData("../../evil", "evil")]
    [InlineData("???", "")]
    [InlineData("con", "con_")]
    [InlineData("NUL", "NUL_")]
    [InlineData("Com1", "Com1_")]
    [InlineData("lpt9!", "lpt9_")]
    [InlineData("COM10", "COM10")]
    [InlineData("console", "console")]
    public void Config_names_are_made_safe(string name, string clean) => Assert.Equal(clean, ConfigStore.Clean(name));

    [Fact]
    public void The_theme_page_is_saved_in_its_own_section()
    {
        var path = Path.Combine(_folder, "settings.json");
        Directory.CreateDirectory(_folder);
        var options = new LaniakeaOptions { ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true };

        var first = MenuSetup.Build(new Sample(), options);
        first.Pages!.Accent = new Vector4(1, 0, 0, 1);
        first.Pages.Scale = 120;
        new SettingsFile(first.Model, path, null).Save();

        var saved = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.NotNull(saved["settings"]?["Fov"]);
        Assert.NotNull(saved["menu"]?["Accent"]);
        Assert.Null(saved["settings"]?["Accent"]);

        var second = MenuSetup.Build(new Sample(), options);
        new SettingsFile(second.Model, path, null).Load();
        Assert.Equal(120, second.Pages!.Scale);
        Assert.Equal(new Vector4(1, 0, 0, 1), second.Pages.Accent);
    }

    [Fact]
    public void Picking_a_preset_brings_its_accent_but_the_saved_accent_wins_at_start()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions { ConfigsFolder = _folder, ThemePage = true });
        var pages = setup.Pages!;
        pages.Preset = "Midnight";
        pages.Accent = new Vector4(0, 1, 0, 1);
        pages.Apply(setup.Skin); // first frame: loaded values stay
        Assert.Equal(new Vector4(0, 1, 0, 1), setup.Skin.Theme.Accent);

        pages.Preset = "Obsidian";
        pages.Apply(setup.Skin);
        Assert.Equal(Theme.Rgb(0xFF4D5E), setup.Skin.Theme.Accent);
        Assert.Equal(Theme.Rgb(0x050506), setup.Skin.Theme.Base);
    }

    [Fact]
    public void Sidebar_opacity_only_fades_the_sidebar()
    {
        var app = new Theme();
        var halfSidebar = ThemeLook.Compose(app, ThemePreset.Default, app.Accent, 1f, sidebarOpacity: 0.5f);
        Assert.Equal(app.Sidebar.W * 0.5f, halfSidebar.Sidebar.W, 3);
        Assert.Equal(app.Base, halfSidebar.Base);
        Assert.Equal(app.Surface, halfSidebar.Surface);
        Assert.Equal(app.Ink, halfSidebar.Ink);
    }

    [Fact]
    public void Sidebar_opacity_cannot_go_below_half_even_with_an_old_saved_value()
    {
        var app = new Theme();
        var faded = ThemeLook.Compose(app, app.Accent, 1f, sidebarOpacity: 0.2f);
        Assert.Equal(app.Sidebar.W * 0.5f, faded.Sidebar.W);
        Assert.Equal(app.SidebarTop.W * 0.5f, faded.SidebarTop.W);
        Assert.Equal(app.SidebarBottom.W * 0.5f, faded.SidebarBottom.W);

        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions { ThemePage = true });
        setup.Pages!.SidebarOpacity = 0.2f;
        var row = setup.Model.AllRows.Single(r => r.Member?.Name == nameof(MenuPages.SidebarOpacity));
        row.Control.Sanitize(row.Member!);
        Assert.Equal(0.5f, setup.Pages.SidebarOpacity);
    }

    [Fact]
    public void Turning_laniakeas_pages_off_leaves_only_yours()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions());
        Assert.Null(setup.Pages); // both are off unless asked for
        Assert.Single(setup.Model.Pages);

        var themeOnly = MenuSetup.Build(new Sample(), new LaniakeaOptions { ThemePage = true });
        Assert.Equal(["Settings", "Theme"], themeOnly.Model.Pages.Select(p => p.Name));
    }

    private sealed class ClashingPage { [Page("Theme")][Toggle] public bool A; }

    [Fact]
    public void A_page_with_the_same_name_as_laniakeas_is_a_clear_error()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MenuSetup.Build(new ClashingPage(), new LaniakeaOptions { ThemePage = true }));
        Assert.Contains("Theme", error.Message);
    }

    [Fact]
    public void Accent_colours_are_worked_out_from_one_colour()
    {
        var theme = ThemeLook.WithAccent(Themes.Dark, new Vector4(1, 0, 0, 1));
        Assert.Equal(new Vector4(1, 0, 0, 0.14f), theme.AccentTint);
        Assert.Equal(0.55f, theme.AccentLine.W);
        Assert.True(theme.Accent2.Y > 0.3f); // lighter
    }

    [Fact]
    public void Menu_opacity_fades_the_page_area_and_cards_but_not_the_sidebar_or_text()
    {
        var plain = ThemeLook.Compose(Themes.Dark, ThemePreset.Default, Themes.Dark.Accent, 0.5f);
        Assert.Equal(0.5f, plain.Base.W);
        Assert.Equal(0.5f, plain.Surface.W, 3);
        Assert.Equal(Themes.Dark.Sidebar.W, plain.Sidebar.W);
        Assert.Equal(Themes.Dark.Ink, plain.Ink);
    }

    [Theory]
    [InlineData("#7C6BFF", 0x7C, 0x6B, 0xFF, 0xFF)]
    [InlineData("7c6bff80", 0x7C, 0x6B, 0xFF, 0x80)]
    [InlineData(" #fff ", 0xFF, 0xFF, 0xFF, 0xFF)]
    public void Hex_codes_paste(string text, int r, int g, int b, int a)
    {
        Assert.True(ColorControl.TryParseHex(text, out var colour));
        Assert.Equal(new Vector4(r / 255f, g / 255f, b / 255f, a / 255f), colour);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("#12345")]
    public void Bad_hex_codes_are_refused(string text) => Assert.False(ColorControl.TryParseHex(text, out _));

    [Fact]
    public void Typed_slider_values_read_like_they_show()
    {
        var percent = new SliderRange(0, 1, 0.05f, "0%", "");
        Assert.Equal("65", percent.Number(0.65f));
        Assert.True(percent.TryParse("80 %", out var value));
        Assert.Equal(0.8f, value, 3);

        var ms = new SliderRange(0, 500, 0, null, " ms");
        Assert.True(ms.TryParse("12,5 ms", out var typed));
        Assert.Equal(12.5f, typed);
        Assert.False(ms.TryParse("fast", out _));
    }

    [Fact]
    public void Picture_file_names_come_from_the_member() =>
        Assert.Equal("app-background", PictureFiles.BaseNameFor("Background"));
}

/// <summary>Uses the current app context, which apps started by other tests replace: so not in parallel with them.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public class NotificationTests
{
    [Fact]
    public void Notifications_keep_errors_when_turned_off()
    {
        Notifications.Clear();
        Notifications.Enabled = false;
        Notifications.Show("hidden");
        Notifications.Show("shown", NoticeKind.Error);
        Notifications.Enabled = true;
        LaniakeaMenu.Notify("hello");
        Assert.Equal(["shown", "hello"], Notifications.Current);
        Notifications.Clear();
    }
}
