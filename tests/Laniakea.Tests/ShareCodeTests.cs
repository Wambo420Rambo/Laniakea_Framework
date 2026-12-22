using System.Numerics;
using System.Text.Json.Nodes;
using Laniakea.Builtin;
using Laniakea.Configs;
using Laniakea.Model;

namespace Laniakea.Tests;

/// <summary>Config codes, theme codes, undo and reset, config hotkeys and the frame-time text.</summary>
[Collection(TestCategories.WindowsDesktopCollection)] // starts an app: one running app per process
public sealed class ShareCodeTests : IDisposable
{
    public enum Mode { Off, Soft, Hard }

    private sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 180)] public float Fov = 42;
        [Slider(1, 10)] public int Count = 3;
        [Dropdown] public Mode Mode;
        [Color] public Vector4 Colour = new(1, 0, 0, 1);
        [Text] public string Name = "me";
        [Keybind] public Bind Trigger = new(Key.F);
        [Text, NotShared] public string Folder = "C:\\mine";
        [Toggle(Hotkey = Key.F6)] public bool Fly;
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-codes-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private LaniakeaApp<Sample> App(Sample settings, string title = "Codes") =>
        LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = title, ConfigsFolder = _folder, AutoSave = true, SettingsFile = Path.Combine(_folder, Guid.NewGuid() + ".json") });

    [Fact]
    public void A_code_round_trips_every_setting_type_but_keys_and_NotShared()
    {
        var from = new Sample { On = true, Fov = 90, Count = 7, Mode = Mode.Hard, Colour = new(0, 1, 0, 0.5f), Name = "pro", Trigger = new(Key.G), Folder = "D:\\x" };
        var code = App(from).Config.ToCode();
        Assert.StartsWith("CFG1-", code);

        var to = new Sample();
        Assert.True(App(to).Config.FromCode(code).Applied);
        Assert.True(to.On);
        Assert.Equal(90, to.Fov);
        Assert.Equal(7, to.Count);
        Assert.Equal(Mode.Hard, to.Mode);
        Assert.Equal(new Vector4(0, 1, 0, 0.5f), to.Colour);
        Assert.Equal("pro", to.Name);
        Assert.Equal(Key.F, to.Trigger.Key);        // key binds stay out by default
        Assert.Equal("C:\\mine", to.Folder);   // [NotShared] never travels
    }

    [Fact]
    public void Keys_travel_when_asked()
    {
        var code = App(new Sample { Trigger = new(Key.G) }).Config.ToCode(includeKeys: true);
        var to = new Sample();
        Assert.True(App(to).Config.FromCode(code).Applied);
        Assert.Equal(Key.G, to.Trigger.Key);
    }

    [Fact]
    public void Bad_codes_are_refused_without_changing_anything()
    {
        var code = App(new Sample { Fov = 90 }).Config.ToCode();
        var parts = code.Split('-', 3);
        var data = parts[2][..parts[2].LastIndexOf('-')];
        var crc = parts[2][(parts[2].LastIndexOf('-') + 1)..];
        var flipped = data[..5] + (data[5] == 'A' ? 'B' : 'A') + data[6..];
        string[] bad =
        [
            App(new Sample(), "Another app").Config.ToCode(),
            $"{parts[0]}-{parts[1]}-{flipped}-{crc}",
            code[..(code.Length / 2)],
            "OLD1-" + new string('A', ShareCode.MaxCodeLength),
            "THM1-" + parts[1] + "-" + data + "-" + crc,
            "", "hello", "{", "{\"settings\":5}",
        ];

        foreach (var text in bad)
        {
            var settings = new Sample();
            Assert.False(App(settings).Config.FromCode(text).Applied);
            Assert.Equal(42, settings.Fov);
        }
    }

    [Fact]
    public void Out_of_range_values_are_kept_in_range_and_unknown_names_skipped()
    {
        var json = new JsonObject { ["Fov"] = 9999, ["Count"] = -5, ["Nope"] = true };
        var code = ShareCode.Encode(ShareCode.ConfigPrefix, "Codes", json);
        var settings = new Sample();
        Assert.True(App(settings).Config.FromCode(code).Applied);
        Assert.Equal(180, settings.Fov);
        Assert.Equal(1, settings.Count);
    }

    [Fact]
    public void Old_plain_json_exports_still_import_and_preview_lists_changes()
    {
        var app = App(new Sample());
        Assert.Equal(["Fov"], app.Config.Preview("{\"settings\":{\"Fov\":10,\"On\":false}}").Select(l => l.Replace(" ", "")));
        Assert.True(app.Config.FromCode("{\"settings\":{\"Fov\":10}}").Applied);
        Assert.Equal(10, app.Settings.Fov);
    }

    [Fact]
    public void Versioned_clipboard_preview_and_apply_migrate_older_json_and_refuse_newer_json()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "Versioned clipboard", SettingsVersion = 2,
            OnMigrate = (document, from) =>
            {
                Assert.Equal(1, from);
                var settings = document["settings"]!.AsObject();
                settings["Fov"] = settings["OldFov"]!.DeepClone();
                return document;
            },
        });

        const string oldConfig = """{"version":1,"settings":{"OldFov":90}}""";
        Assert.Equal(["Fov"], app.Config.Preview(oldConfig));
        Assert.Equal(42, app.Settings.Fov);
        Assert.True(app.Config.FromCode(oldConfig).Applied);
        Assert.Equal(90, app.Settings.Fov);

        const string newerConfig = """{"version":3,"settings":{"Fov":5}}""";
        Assert.Empty(app.Config.Preview(newerConfig));
        Assert.False(app.Config.FromCode(newerConfig).Applied);
        Assert.Equal(90, app.Settings.Fov);
    }

    [Fact]
    public void A_huge_unpacked_code_is_refused()
    {
        var json = new JsonObject { ["Name"] = new string('a', 2 * 1024 * 1024) };
        Assert.Throws<InvalidOperationException>(() => ShareCode.Encode(ShareCode.ConfigPrefix, "Codes", json));
        // Construct an oversized foreign code independently of the guarded writer.
        using var stream = new MemoryStream();
        using (var compressor = new System.IO.Compression.BrotliStream(stream, System.IO.Compression.CompressionLevel.Fastest, true))
            compressor.Write(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()));
        var data = Convert.ToBase64String(stream.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var code = $"CFG1-{ShareCode.AppId("Codes")}-{data}-{Crc32.Of(System.Text.Encoding.ASCII.GetBytes(data)):x8}";
        Assert.False(App(new Sample()).Config.FromCode(code).Applied);
    }

    [Fact]
    public void Undo_puts_back_the_last_change_and_a_drag_is_one_step()
    {
        var settings = new Sample();
        var setup = MenuSetup.Build(settings, new LaniakeaOptions { ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        var changes = setup.Changes;
        var fov = setup.Model.AllRows.First(r => r.Member?.Name == "Fov");

        foreach (var value in new[] { 50f, 60f, 70f })
        {
            settings.Fov = value;
            changes.Check(ChangeReason.User, [fov]);
        }

        settings.On = true;
        changes.Check(ChangeReason.User);

        Assert.NotNull(changes.Undo());
        Assert.False(settings.On);
        Assert.NotNull(changes.Undo());
        Assert.Equal(42, settings.Fov);
        Assert.Null(changes.Undo());
    }

    [Fact]
    public void Reset_one_row_goes_back_to_the_default_and_Ctrl_Z_brings_it_back()
    {
        var settings = new Sample { Fov = 100 };
        var setup = MenuSetup.Build(settings, new LaniakeaOptions { ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        var fov = setup.Model.AllRows.First(r => r.Member?.Name == "Fov");
        setup.Changes.Check(ChangeReason.Load);

        Assert.True(setup.Changes.ResetRow(fov));
        Assert.Equal(42, settings.Fov);
        Assert.NotNull(setup.Changes.Undo()); // owner decision 2026-12-08: the notice says "Ctrl+Z to undo"
        Assert.Equal(100, settings.Fov);
    }

    [Fact]
    public void External_code_game_and_startup_changes_leave_user_history_alone()
    {
        var settings = new Sample();
        var setup = MenuSetup.Build(settings, new LaniakeaOptions { ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        var changes = setup.Changes;
        settings.Fov = 50;
        changes.Check(ChangeReason.User);
        foreach (var reason in new[] { ChangeReason.Code, ChangeReason.Load, ChangeReason.Game })
        {
            settings.Fov += 1;
            changes.Check(reason);
        }

        Assert.Equal(1, changes.History.Count);
        Assert.NotNull(changes.Undo());
        Assert.Equal(42, settings.Fov); // the user's edit is taken back, to its own "before"
        Assert.Null(changes.Undo());
    }

    [Fact]
    public void A_right_click_reset_can_be_undone()
    {
        var settings = new Sample();
        var setup = MenuSetup.Build(settings, new LaniakeaOptions { ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        var changes = setup.Changes;
        var fov = setup.Model.AllRows.First(row => row.Member?.Name == nameof(Sample.Fov));
        var before = settings.Fov;
        settings.Fov = before + 7;
        changes.Check(ChangeReason.User);

        Assert.True(changes.ResetRow(fov));
        Assert.Equal(before, settings.Fov);
        Assert.NotNull(changes.Undo());
        Assert.Equal(before + 7, settings.Fov); // the reset is taken back, not the edit before it
    }

    [Fact]
    public void Theme_codes_carry_the_look_but_not_the_picture()
    {
        var first = MenuSetup.Build(new Sample(), new LaniakeaOptions { Title = "Codes", ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        first.Pages!.Preset = "Default";
        first.Pages.Accent = new Vector4(0.1f, 0.2f, 0.3f, 1);
        first.Pages.Opacity = 0.7f;
        first.Pages.Background = "C:\\pic.png";
        var rows = first.Pages.ThemeRows().Where(r => r.Saved && r.Member!.Shared);
        var code = ShareCode.Encode(ShareCode.ThemePrefix, "Codes", Persistence.SettingsJson.Write(rows, hotkeys: false));
        Assert.StartsWith("THM1-", code);

        var second = MenuSetup.Build(new Sample(), new LaniakeaOptions { Title = "Codes", ConfigsFolder = _folder, ConfigsPage = true, ThemePage = true });
        Assert.Null(ShareCode.Decode(ShareCode.ThemePrefix, "Codes", code, out var theme));
        Assert.False(theme.ContainsKey("Background"));
        Persistence.SettingsJson.Read(second.Pages!.ThemeRows(), theme);
        Assert.Equal(0.7f, second.Pages.Opacity);
        Assert.Equal(new Vector4(0.1f, 0.2f, 0.3f, 1), second.Pages.Accent);
        Assert.Null(second.Pages.Background);
    }

    [Fact]
    public void Config_hotkeys_and_autoload_are_saved_with_the_card()
    {
        var control = new ConfigsControl();
        var list = new ConfigList(new ConfigStore(() => [], _folder)) { Active = "Rage", Autoload = "Legit" };
        list.Hotkeys["Legit"] = Key.F7;
        var json = control.ToJson(list)!;

        var back = new ConfigList(new ConfigStore(() => [], _folder));
        Assert.True(control.FromJson(json, ref back));
        Assert.Equal("Rage", back.Active);
        Assert.Equal("Legit", back.Autoload);
        Assert.Equal(Key.F7, back.Hotkeys["legit"]);

        var old = new ConfigList(new ConfigStore(() => [], _folder));
        Assert.True(control.FromJson(JsonValue.Create("Rage"), ref old)); // a file from before config hotkeys
        Assert.Equal("Rage", old.Active);
    }

    [Fact]
    public void Autoload_loads_the_marked_config_at_start()
    {
        var settings = new Sample();
        var settingsFile = Path.Combine(_folder, "auto.json");
        var options = new LaniakeaOptions { Title = "auto-" + Guid.NewGuid().ToString("N"), ConfigsFolder = _folder, ConfigsPage = true, AutoSave = true, SettingsFile = settingsFile };
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "Legit.json"), "{\"version\":1,\"settings\":{\"Fov\":12}}");
        File.WriteAllText(settingsFile, "{\"menu\":{\"Configs\":{\"active\":\"\",\"autoload\":\"Legit\",\"keys\":{}}}}");

        using var app = LaniakeaMenu.Create(settings, options);
        app.Attach(new FakeBackend());
        Assert.Equal(12, settings.Fov);
    }

    [Fact]
    public void Frame_times_show_in_the_watermark_text()
    {
        Assert.Equal("144 fps   21:07", Host.Watermark.Details((144, 21 * 60 + 7, -1, -1)));
        Assert.Equal("60 fps   menu 0.12 ms   draw 1.05 ms   09:30", Host.Watermark.Details((60, 9 * 60 + 30, 12, 105)));
    }

    [Fact]
    public void A_code_must_match_one_complete_prefix_and_identity_pair()
    {
        var code = ShareCode.EncodeFor("CFG1", "second", new JsonObject { ["On"] = true });
        Assert.NotNull(ShareCode.DecodeAny([("CFG1", "first"), ("OLD", "second")], false, code, out _));
        Assert.Null(ShareCode.DecodeAny([("OLD", "first"), ("cfg1", "SECOND")], false, code, out _));
    }

    private sealed class HiddenKeys
    {
        [Saved] public List<Key> Shortcuts = [Key.F6];
        [Saved] public Key? Optional = Key.F7;
        [Toggle] public bool Enabled;
    }

    [Fact]
    public void Keyless_exports_exclude_hidden_key_collections_and_nullable_keys()
    {
        var model = MenuModel.Build(new HiddenKeys());
        var sharing = new ConfigSharing(() => model.AllRows, "keys");
        Assert.Null(sharing.Read(sharing.ToCode(false), out var without));
        Assert.Single(without);
        Assert.True(without.ContainsKey("Enabled"));
        Assert.Null(sharing.Read(sharing.ToCode(true), out var all));
        Assert.True(all.ContainsKey("Shortcuts"));
        Assert.True(all.ContainsKey("Optional"));
    }
}
