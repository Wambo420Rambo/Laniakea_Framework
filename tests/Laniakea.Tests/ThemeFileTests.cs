using System.Numerics;
using System.Text.RegularExpressions;
using ImGuiNET;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Tests;

/// <summary>Theme files with parents, the live themes folder, the editor and tokens.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed partial class ThemeFileTests : IDisposable
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "ThemeFixtures");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-themes-{Guid.NewGuid():N}");
    private readonly IntPtr _context;

    public ThemeFileTests()
    {
        Directory.CreateDirectory(_folder);
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static (ThemeRegistry Registry, List<string> Problems) Fixture()
    {
        var problems = new List<string>();
        return (new ThemeRegistry(Themes.Dark, null, Fixtures, problems.Add), problems);
    }

    [Fact]
    public void Good_partial_and_broken_files_load_as_far_as_they_can_and_never_throw()
    {
        var (registry, problems) = Fixture();
        Assert.Equal(["Default", "Midnight", "Graphite", "Obsidian", "Rose"], registry.Names.Take(5));
        Assert.Contains("Ocean", registry.Names);
        Assert.Contains("Ocean Deep", registry.Names);
        Assert.Contains("partial", registry.Names); // no name: the file's name
        Assert.Contains("Odd", registry.Names);
        Assert.Contains("Orphan", registry.Names);
        Assert.DoesNotContain("Broken", registry.Names);
        Assert.DoesNotContain("Loop A", registry.Names);
        Assert.Equal(ThemeLook.Preset(Themes.Dark, ThemePreset.Midnight), registry.Get("Midnight")); // a file can't take a preset's name

        Assert.Contains(problems, p => p.StartsWith("broken.json isn't valid JSON (line 2)"));
        Assert.Contains("bad-values.json: line 3: \"Accent\" has a value that doesn't fit, so the parent's is kept", problems);
        Assert.Contains("bad-values.json: line 4: \"CardRadius\" has a value that doesn't fit, so the parent's is kept", problems);
        Assert.Contains("bad-values.json: line 5: \"Acent\" isn't a theme value, so it was skipped", problems);
        Assert.Contains("bad-values.json: line 6: \"Toggle.Wdth\" isn't a theme value, so it was skipped", problems);
        Assert.Contains(problems, p => p.StartsWith("orphan.json: its parent \"Nope\" doesn't exist"));
        Assert.Contains(problems, p => p.StartsWith("loop-a.json: its parent \"Loop B\" leads back"));
        Assert.Contains(problems, p => p.StartsWith("taken.json: \"Midnight\" is a built-in theme's name"));
    }

    [Fact]
    public void A_file_changes_only_what_it_lists_and_children_inherit_it()
    {
        var (registry, _) = Fixture();
        var midnight = registry.Get("Midnight")!;
        var ocean = registry.Get("Ocean")!;
        Assert.Equal(Theme.Rgb(0x33AAFF), ocean.Accent);
        Assert.Equal(Theme.Rgb(0x33AAFF) with { W = 0.14f }, ocean.AccentTint); // follows the accent
        Assert.Equal(new Vector4(0.05f, 0.08f, 0.12f, 1f), ocean.Surface);
        Assert.Equal(0x22 / 255f, ocean.Line.W, 3);
        Assert.Equal((9f, 36f), (ocean.CardRadius, ocean.Toggle.Width));
        Assert.Equal(midnight.Base, ocean.Base);
        Assert.Equal(midnight.Toggle.Height, ocean.Toggle.Height);

        var deep = registry.Get("Ocean Deep")!;
        Assert.Equal(ocean.Accent, deep.Accent);
        Assert.Equal(Theme.Rgb(0x000000), deep.Surface2);

        var odd = registry.Get("Odd")!;
        Assert.Equal(Themes.Dark.Accent, odd.Accent);
        Assert.Equal(Themes.Dark.CardRadius, odd.CardRadius);
        Assert.Equal(22f, odd.Toggle.Height);
        Assert.Equal(Theme.Rgb(0xAABBCC), odd.Ink);
        Assert.Equal(Theme.Rgb(0x00FF00), registry.Get("Orphan")!.Accent);
    }

    [Fact]
    public void A_written_theme_reads_back_the_same()
    {
        var (registry, _) = Fixture();
        var text = ThemeJson.Write(registry.Get("Ocean")!, registry.Get("Midnight")!, "Copy", "Midnight");
        Assert.DoesNotContain("Base", text); // only what differs
        var header = ThemeJson.ReadHeader(text, "x", out var json, out _)!;
        Assert.Equal(new ThemeJson.Header("Copy", "Midnight"), header);
        var problems = new List<string>();
        var back = ThemeJson.Apply(registry.Get("Midnight")!, json!, text, problems)!;
        Assert.Empty(problems);
        Assert.Equal(text, ThemeJson.Write(back, registry.Get("Midnight")!, "Copy", "Midnight")); // colours are kept to 8 bits a channel
        Assert.Equal(registry.Get("Ocean")!.CardRadius, back.CardRadius);
    }

    [Fact]
    public void A_theme_file_with_a_zero_or_negative_size_is_rejected_and_the_theme_stays()
    {
        File.WriteAllText(Path.Combine(_folder, "zero.json"), """{"name":"Zero","BodyFontSize":0}""");
        File.WriteAllText(Path.Combine(_folder, "negative.json"), """{"name":"Negative","Toggle":{"Width":-2}}""");
        var problems = new List<string>();
        var registry = new ThemeRegistry(Themes.Dark, null, _folder, problems.Add);

        Assert.DoesNotContain("Zero", registry.Names);
        Assert.DoesNotContain("Negative", registry.Names);
        Assert.Equal(Themes.Dark, registry.Get("Default"));
        Assert.Contains(problems, p => p.Contains("\"BodyFontSize\" must be greater than zero"));
        Assert.Contains(problems, p => p.Contains("\"Toggle.Width\" must be greater than zero"));
    }

    [Fact]
    public void A_theme_font_size_change_asks_for_fresh_fonts_and_the_new_size_is_baked()
    {
        var backend = new FakeBackend();
        var app = LaniakeaMenu.Create(new global::Settings(), new LaniakeaOptions
        {
            Title = "fonts-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            ThemePage = true,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "fonts.json"),
        });
        var frame = app.Attach(backend);
        Fonts.UseBuiltIn();
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
        var pages = app.Setup.Pages!;
        var before = backend.FontRequests;

        pages.EditedTheme = pages.Picked with { BodyFontSize = 20f };
        for (var i = 0; i < 4; i++)
        {
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        Thread.Sleep(350);
        for (var i = 0; i < 4; i++)
        {
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        Assert.True(backend.FontRequests > before, "The theme's new font size did not ask for a rebake.");
        Assert.Equal(20f, Fonts.RequestedSizes.Body);
        app.Dispose();
    }

    [Fact]
    public void The_themes_folder_is_read_again_when_a_file_is_added_saved_or_removed()
    {
        var registry = new ThemeRegistry(Themes.Dark, new Dictionary<string, Theme> { ["Mine"] = Themes.Dark with { CardRadius = 1 } }, _folder, _ => { });
        Assert.Contains("Mine", registry.Names);
        var file = Path.Combine(_folder, "live.json");
        File.WriteAllText(file, """{ "name": "Live", "CardRadius": 2 }""");
        registry.Tick(0);
        Assert.Equal(2f, registry.Get("Live")!.CardRadius);

        File.WriteAllText(file, """{ "name": "Live", "CardRadius": 3, "FrameRadius": 1 }""");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        var version = registry.Version;
        registry.Tick(500);
        Assert.Equal(version, registry.Version); // checked at most once a second
        registry.Tick(1500);
        Assert.Equal(3f, registry.Get("Live")!.CardRadius);

        File.Delete(file);
        registry.Tick(3000);
        Assert.Null(registry.Get("Live"));
    }

    [Fact]
    public void The_theme_page_picks_file_themes_and_shows_edits_live()
    {
        var options = new LaniakeaOptions { ThemesFolder = Path.Combine(AppContext.BaseDirectory, "SampleThemes"), ConfigsFolder = _folder, ThemePage = true };
        var setup = Laniakea.Builtin.MenuSetup.Build(new global::Settings(), options);
        var pages = setup.Pages!;
        Assert.Contains("Frost", pages.ThemeNames);
        Assert.Contains("Ember", pages.ThemeNames);
        var skin = setup.Skin;
        pages.Apply(skin);
        pages.Preset = "Frost";
        pages.Apply(skin);
        Assert.Equal(Theme.Rgb(0x7FD8FF), skin.Theme.Accent);
        Assert.Equal(10f, skin.Theme.CardRadius);

        pages.EditedTheme = pages.Picked with { Ink = Theme.Rgb(0x123456) };
        pages.Apply(skin);
        Assert.Equal(Theme.Rgb(0x123456), skin.Theme.Ink);
        pages.Preset = "Ember";
        pages.Apply(skin);
        Assert.Null(pages.EditedTheme); // picking another theme drops unsaved edits
        Assert.Equal(Theme.Rgb(0xFF7A3D), skin.Theme.Accent);
    }

    [Fact]
    public void The_colour_editor_opens_as_a_panel_and_saves_a_theme_file()
    {
        var app = LaniakeaMenu.Create(new global::Settings(), new LaniakeaOptions
        {
            Title = "themes-" + Guid.NewGuid().ToString("N"),
            ThemesFolder = _folder,
            ConfigsFolder = _folder,
            ThemePage = true,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var pages = app.Setup.Pages!;
        pages.OpenEditor!();
        Assert.Contains(ThemeEditor.PanelName, app.Panels.Names);
        for (var i = 0; i < 3; i++)
        {
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        pages.EditedTheme = pages.Picked with { Danger = Theme.Rgb(0x010203) };
        var text = ThemeJson.Write(pages.EditedTheme, pages.Picked, "Mine", pages.Preset);
        File.WriteAllText(Path.Combine(_folder, "mine.json"), text);
        pages.Themes.Reload();
        Assert.Equal(Theme.Rgb(0x010203), pages.Themes.Get("Mine")!.Danger);
        pages.CloseEditor!();
        Assert.DoesNotContain(ThemeEditor.PanelName, app.Panels.Names);
        app.Dispose();
    }

    [Fact]
    public void Animations_use_the_theme_speed_unless_given_one()
    {
        var context = Laniakea.Host.LaniakeaContext.Current;
        context.AnimationSpeed = 1000f;
        Anim.Toward("speed-test", 0f);
        Assert.Equal(1f, Anim.Toward("speed-test", 1f), 2); // a very fast theme gets there in one frame
        context.AnimationSpeed = Anim.DefaultSpeed;
        Anim.Toward("speed-test-2", 0f);
        Assert.InRange(Anim.Toward("speed-test-2", 1f), 0.1f, 0.5f);
    }

    // A guard rail: built-in controls get their look only from theme tokens.
    // Colour literals are allowed where tokens are defined, in the colour
    // picker (its hue and shade squares are the colours themselves), and in the
    // painter's primitives (an image's white tint, an overlay text outline).
    [Fact]
    public void No_colour_is_hard_coded_outside_the_theme()
    {
        string[] allowed = ["Theme.cs", "ThemeLook.cs", "ZonePickerStyle.cs", "ColorControl.cs", "ThemeTokens.cs", "ThemeJson.cs", "Painter.Image.cs", "Painter.Screen.cs"];
        var source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Laniakea"));
        var found = new List<string>();
        foreach (var file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || allowed.Contains(Path.GetFileName(file))) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                if (!lines[i].TrimStart().StartsWith("///") && ColourLiteral().IsMatch(lines[i]))
                    found.Add($"{Path.GetRelativePath(source, file)}:{i + 1}: {lines[i].Trim()}");
        }

        Assert.True(found.Count == 0, "Use a theme token instead:\n" + string.Join("\n", found));
    }

    [GeneratedRegex(@"Rgb\(0x|new Vector4\(\s*[0-9.]+f?\s*,|Vector4\.One\b")]
    private static partial Regex ColourLiteral();
}
