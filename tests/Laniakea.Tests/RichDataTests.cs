using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>[Saved] data, nested settings, lists, ItemsFrom and migrations.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class RichDataTests : IDisposable
{
    public sealed record Spot(string Name, int X);

    public sealed class Waypoint
    {
        [Text] public string Name = "";
        [Slider(0, 100)] public float X;
        [Toggle] public bool On;
    }

    public sealed class Aim
    {
        [Toggle] public bool Enabled;
        [Slider(0, 180)] public float Fov = 90;
        [Toggle, SavedAs("smooth")] public bool Smooth;
    }

    public sealed class Esp
    {
        [Toggle] public bool Boxes = true;
    }

    public sealed class Settings
    {
        [Toggle] public bool On;
        [Section("Aim")] public Aim Aim = new();
        [Page("Visuals")] public Esp Esp = new();
        [Saved] public List<Spot> Spots = [];
        [Saved] public Dictionary<string, int> Counts = [];
        [Saved] public Spot Home = new("home", 1);
        [ListOf(typeof(Waypoint))] public List<Waypoint> Points = [];
        [Dropdown(ItemsFrom = nameof(Profiles))] public string Profile = "";

        public List<string> ProfileNames = ["Legit", "Rage"];

        public int ProfileReads;

        public IEnumerable<string> Profiles
        {
            get
            {
                ProfileReads++;
                return ProfileNames;
            }
        }
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-rich-{Guid.NewGuid():N}");

    public RichDataTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 900);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private LaniakeaOptions Options(int version = 1, Func<JsonObject, int, JsonObject>? migrate = null) => new()
    {
        Title = "rich-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        SettingsVersion = version,
        OnMigrate = migrate,
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static Settings Filled()
    {
        var settings = new Settings { On = true, Profile = "Rage" };
        settings.Aim.Fov = 42;
        settings.Aim.Smooth = true;
        settings.Esp.Boxes = false;
        settings.Spots.Add(new Spot("a", 3));
        settings.Counts["kills"] = 7;
        settings.Home = new Spot("base", 9);
        settings.Points.Add(new Waypoint { Name = "Mid", X = 50, On = true });
        return settings;
    }

    private static void AssertFilled(Settings loaded)
    {
        Assert.True(loaded.On);
        Assert.Equal(42, loaded.Aim.Fov);
        Assert.True(loaded.Aim.Smooth);
        Assert.False(loaded.Esp.Boxes);
        Assert.Equal([new Spot("a", 3)], loaded.Spots);
        Assert.Equal(7, loaded.Counts["kills"]);
        Assert.Equal(new Spot("base", 9), loaded.Home);
        Assert.Equal(("Mid", 50f, true), (loaded.Points.Single().Name, loaded.Points[0].X, loaded.Points[0].On));
        Assert.Equal("Rage", loaded.Profile);
    }

    [Fact]
    public void Every_shape_round_trips_through_the_settings_file()
    {
        var options = Options();
        var app = LaniakeaMenu.Create(Filled(), options);
        app.Attach(new FakeBackend());
        app.Set(_ => { }); // marks nothing; Dispose saves what is there
        app.Dispose();

        var json = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!;
        Assert.Equal(42f, json["Aim.Fov"]!.GetValue<float>());
        Assert.True(json["Aim.smooth"]!.GetValue<bool>());
        Assert.Equal("Rage", json["Profile"]!.GetValue<string>());

        var again = LaniakeaMenu.Create(new Settings(), options);
        again.Attach(new FakeBackend());
        AssertFilled(again.Settings);
        again.Dispose();
    }

    [Fact]
    public void Every_shape_round_trips_through_a_config_code()
    {
        var options = Options();
        var from = LaniakeaMenu.Create(Filled(), options);
        var code = from.Config.ToCode();
        from.Dispose();

        var to = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions { Title = options.Title, ConfigsFolder = _folder, AutoSave = true, SettingsFile = Path.Combine(_folder, "t.json") });
        Assert.True(to.Config.FromCode(code).Applied);
        AssertFilled(to.Settings);
        to.Dispose();
    }

    [Fact]
    public void Nested_classes_become_cards_and_pages_and_saved_fields_have_no_row()
    {
        var setup = Laniakea.Builtin.MenuSetup.Build(new Settings(), new LaniakeaOptions { ConfigsPage = false, ThemePage = false });
        var pages = setup.Model.Pages;
        Assert.Equal(["Settings", "Visuals"], pages.Select(page => page.Name));
        Assert.Equal("Aim", pages[0].Sections[1].Title);
        Assert.Equal(["Aim.Enabled", "Aim.Fov", "Aim.Smooth"], pages[0].Sections[1].Rows.Select(row => row.Member!.Name));
        Assert.Equal("Esp.Boxes", pages[1].Sections[0].Rows.Single().Member!.Name);
        var shown = pages.SelectMany(page => page.Sections).SelectMany(section => section.Rows).Select(row => row.Member?.Name).ToList();
        Assert.DoesNotContain("Spots", shown);
        Assert.Contains(setup.Model.AllRows, row => row.Member?.Name == "Spots");
    }

    [Fact]
    public void Reset_watch_and_changes_reach_nested_members()
    {
        var app = LaniakeaMenu.Create(Filled(), Options());
        var seen = new List<float>();
        using var watch = app.Watch(s => s.Aim.Fov, seen.Add);
        var names = new List<string>();
        app.Changed += change => names.Add(change.Name);
        app.Set(s => s.Aim.Fov = 12);
        Assert.Equal([12f], seen);
        Assert.Contains("Aim.Fov", names);

        var settings = Filled();
        var setup = Laniakea.Builtin.MenuSetup.Build(settings, new LaniakeaOptions());
        var file = new SettingsFile(setup.Model, null, setup.CreateDefaults, setup.Changes);
        file.Reset(0);
        Assert.Equal(90, settings.Aim.Fov);
        Assert.True(settings.Esp.Boxes);
        Assert.Empty(settings.Spots);
        Assert.Empty(settings.Points);
        Assert.Equal(((Settings)setup.Changes.Snapshot()).Aim.Fov, settings.Aim.Fov);
        app.Dispose();
    }

    private sealed class NullNested
    {
        [Section("Aim")] public Aim? Aim;
    }

    private sealed class BadItems
    {
        [Dropdown(ItemsFrom = "Nope")] public string Pick = "";
    }

    private sealed class WrongListType
    {
        [ListOf(typeof(Waypoint))] public List<string> Points = [];
    }

    [Fact]
    public void Mistakes_are_named_at_start_up()
    {
        Assert.Contains("is null", Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new NullNested(), Options())).Message);
        Assert.Contains("ItemsFrom = \"Nope\"", Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new BadItems(), Options())).Message);
        Assert.Contains("List<", Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new WrongListType(), Options())).Message);
    }

    public sealed class Picker
    {
        [Dropdown(ItemsFrom = nameof(Profiles))] public string Profile = "Old";

        public int ProfileReads;

        public IEnumerable<string> Profiles()
        {
            ProfileReads++;
            return ["Legit", "Rage"];
        }
    }

    [Fact]
    public void ItemsFrom_reads_the_items_when_drawn_not_every_frame_and_keeps_a_missing_one()
    {
        var settings = new Picker();
        var app = LaniakeaMenu.Create(settings, Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Settings");
        for (var i = 0; i < 5; i++) Frame(frame);
        app.Dispose();
        Assert.Equal("Old", settings.Profile); // not in the list, still kept
        Assert.Equal(1, settings.ProfileReads);
    }

    public sealed class ListOnly
    {
        [ListOf(typeof(Waypoint))] public List<Waypoint> Points = [new() { Name = "A" }, new(), new() { Name = "C" }];
        [Section("Aim")] public Aim Aim = new();
    }

    [Fact]
    public void A_page_with_an_open_list_and_a_nested_card_draws_without_allocating()
    {
        var settings = new ListOnly();
        var app = LaniakeaMenu.Create(settings, Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Settings");
        Frame(frame);
        foreach (var control in FindLists(app)) control.OpenAll();
        for (var i = 0; i < 300; i++) Frame(frame);
        Assert.True(Height(app) > 200f, "the open items' rows are drawn");
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++) Frame(frame);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 60;
        app.Dispose();
        Assert.Equal(0, bytes);
    }

    private static IEnumerable<Laniakea.Lists.ListControl<Waypoint>> FindLists(LaniakeaApp<ListOnly> app) =>
        Rows(app).Select(row => row.Control).OfType<Laniakea.Lists.ListControl<Waypoint>>();

    private static float Height(LaniakeaApp<ListOnly> app) => FindLists(app).Single().Height(Themes.Dark);

    private static IEnumerable<Laniakea.Model.Row> Rows(LaniakeaApp<ListOnly> app)
    {
        var setup = app.Setup;
        return setup.Model.AllRows;
    }

    [Fact]
    public void A_file_from_the_previous_version_is_migrated_then_saved_as_the_new_one()
    {
        var calledWith = 0;
        var options = Options(2, (file, from) =>
        {
            calledWith = from;
            var saved = (JsonObject)file["settings"]!;
            if (saved["Fov"] is { } fov) saved["Aim.Fov"] = fov.DeepClone();
            return file;
        });
        File.WriteAllText(options.SettingsFile!, """{"version":1,"settings":{"On":true,"Fov":33}}""");

        var app = LaniakeaMenu.Create(new Settings(), options);
        app.Attach(new FakeBackend());
        Assert.Equal(1, calledWith);
        Assert.Equal(33, app.Settings.Aim.Fov);
        Assert.True(app.Settings.On);
        app.Set(s => s.On = false);
        app.Dispose();

        Assert.Equal(2, JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["version"]!.GetValue<int>());
    }

    [Fact]
    public void A_migration_that_throws_keeps_the_old_file_aside()
    {
        var options = Options(3, (_, _) => throw new InvalidOperationException("boom"));
        File.WriteAllText(options.SettingsFile!, """{"version":2,"settings":{"On":true}}""");
        var app = LaniakeaMenu.Create(new Settings(), options);
        app.Attach(new FakeBackend());
        Assert.False(app.Settings.On);
        app.Dispose();
        Assert.True(File.Exists(Path.Combine(_folder, "s.bad.json")));
    }

    [Fact]
    public void A_failing_migration_keeps_every_earlier_copy_of_the_settings()
    {
        Func<JsonObject, int, JsonObject> broken = (_, _) => throw new InvalidOperationException("oops");
        var options = Options(2, broken);
        var path = options.SettingsFile!;
        File.WriteAllText(path, """{"version":1,"settings":{"Aim.Fov":11}}""");
        var first = LaniakeaMenu.Create(new Settings(), options);
        first.Attach(new FakeBackend());
        first.Dispose();
        var bad = Path.Combine(_folder, "s.bad.json");
        Assert.Contains("\"Aim.Fov\":11", File.ReadAllText(bad));

        File.WriteAllText(path, """{"version":1,"settings":{"Aim.Fov":22}}""");
        var second = LaniakeaMenu.Create(new Settings(), Options(2, broken));
        second.Attach(new FakeBackend());
        second.Dispose();

        Assert.Contains("\"Aim.Fov\":11", File.ReadAllText(bad)); // the first copy survives
        var later = Directory.GetFiles(_folder, "s.bad-*.json");
        Assert.Single(later);
        Assert.Contains("\"Aim.Fov\":22", File.ReadAllText(later[0]));
    }
}
