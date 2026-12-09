using System.Numerics;
using ImGuiNET;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Values from files, configs and code stay inside what their control allows.
public sealed class SanitizeTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Color] public Vector4 Colour = new(1f, 1f, 1f, 1f);
        [Dropdown("A", "B", "C")] public int Mode = 1;
        [TextList] public List<string> Names = [];
        [Profile] public UserProfile Profile = new();
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-sanitize-{Guid.NewGuid():N}");

    public SanitizeTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private (Sample Settings, MenuModel Model, string Path) Build()
    {
        var settings = new Sample();
        var model = MenuModel.Build(settings);
        return (settings, model, Path.Combine(_folder, "s.json"));
    }

    [Fact]
    public void Colours_are_clamped_and_NaN_or_infinity_never_reach_the_picker()
    {
        var (settings, model, _) = Build();
        settings.Colour = new Vector4(float.NaN, float.PositiveInfinity, float.NegativeInfinity, 7f);
        var row = model.AllRows.Single(r => r.Member?.Name == nameof(Sample.Colour));
        row.Control.Sanitize(row.Member!);
        Assert.Equal(new Vector4(0f, 1f, 0f, 1f), settings.Colour);
    }

    [Fact]
    public void A_saved_colour_out_of_range_is_clamped_when_the_file_loads()
    {
        var (settings, model, path) = Build();
        File.WriteAllText(path, """{"settings":{"Colour":{"X":2.5,"Y":-1,"Z":0.25,"W":3}}}""");
        new SettingsFile(model, path, null).Load();
        Assert.Equal(new Vector4(1f, 0f, 0.25f, 1f), settings.Colour);
    }

    [Fact]
    public void A_dropdown_whose_saved_option_is_gone_keeps_its_default_and_direct_values_are_sanitized()
    {
        var (settings, model, path) = Build();
        File.WriteAllText(path, """{"settings":{"Mode":"Gone"}}""");
        Assert.Equal(0, new SettingsFile(model, path, null).Load());
        Assert.Equal(1, settings.Mode); // the class's default

        File.WriteAllText(path, """{"settings":{"Mode":"C"}}""");
        Assert.Equal(1, new SettingsFile(model, path, null).Load());
        Assert.Equal(2, settings.Mode);

        var row = model.AllRows.Single(r => r.Member?.Name == nameof(Sample.Mode));
        settings.Mode = 99;
        row.Control.Sanitize(row.Member!);
        Assert.Equal(0, settings.Mode);
        settings.Mode = -5;
        row.Control.Sanitize(row.Member!);
        Assert.Equal(0, settings.Mode);
    }

    [Fact]
    public void Null_text_list_entries_are_dropped_on_the_load_and_direct_paths()
    {
        var (settings, model, path) = Build();
        File.WriteAllText(path, """{"settings":{"Names":[null,"Alice",null,"Bob"]}}""");
        new SettingsFile(model, path, null).Load();
        Assert.Equal(["Alice", "Bob"], settings.Names);

        var row = model.AllRows.Single(r => r.Member?.Name == nameof(Sample.Names));
        settings.Names = [null!, "Cleo", null!];
        row.Control.Sanitize(row.Member!);
        Assert.Equal(["Cleo"], settings.Names);
    }

    [Fact]
    public void A_null_profile_name_loads_as_empty_and_does_not_crash()
    {
        var (settings, model, path) = Build();
        File.WriteAllText(path, """{"settings":{"Profile":{"Name":null,"Tagline":null,"Picture":null}}}""");
        new SettingsFile(model, path, null).Load();
        Assert.Equal("", settings.Profile.Name);
        Assert.Equal("", settings.Profile.Tagline);
    }
}

// A profile loaded with a null name must draw (the sidebar reads it).
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class NullProfileRenderTests : IDisposable
{
    private sealed class Sample
    {
        [Profile] public UserProfile Profile = new() { Name = null!, Tagline = null! };
    }

    private readonly IntPtr _context;

    public NullProfileRenderTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    [Fact]
    public void The_sidebar_draws_a_profile_whose_name_is_null()
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "null-profile-" + Guid.NewGuid().ToString("N"),
            ConfigsPage = false,
            ThemePage = false,
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        for (var i = 0; i < 2; i++)
        {
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        Assert.Null(app.Error);
        app.Dispose();
    }
}
