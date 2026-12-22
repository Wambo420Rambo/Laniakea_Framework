using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Laniakea.Configs;
using Laniakea.Model;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ListPrivacyTests : IDisposable
{
    public sealed class Item
    {
        [Text] public string Label = "default";
        [Text, NotShared, JsonPropertyName("machine_path")] public string Local = "local-default";
        [Text, NotSaved] public string Transient = "transient-default";
        [ListOf(typeof(Child))] public List<Child> Children = [];
    }

    public sealed class Child
    {
        [Text] public string Public = "child";
        [Text, NotShared] public string Local = "child-local-default";
        [Text, NotSaved] public string Transient = "child-transient-default";
    }

    public sealed class PlainItem
    {
        [Slider(0, 100)] public int Number;
    }

    public sealed class Settings
    {
        [ListOf(typeof(Item))] public List<Item> Items = [];
        [ListOf(typeof(PlainItem))] public List<PlainItem> Plain = [new() { Number = 1 }];
        [Toggle] public bool Toggle;
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("LaniakeaListPrivacy-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LaniakeaApp<Settings> App(Settings settings) => LaniakeaMenu.Create(settings, new LaniakeaOptions
    {
        Title = "ListPrivacy",
        AutoSave = true,
        SettingsFile = Path.Combine(_folder, "state.json"),
        ConfigsFolder = _folder,
        DataDirectory = _folder,
        ErrorDialog = ErrorDialog.Never,
    });

    private static Item First() => new()
    {
        Label = "first",
        Local = "private-root",
        Transient = "transient-root",
        Children = [new() { Public = "shared-child", Local = "private-child", Transient = "transient-child" }],
    };

    private const string Legacy = """
        {"version":1,"settings":{"Items":[{"Label":"legacy","machine_path":"legacy-local","Transient":"legacy-transient",
          "Children":[{"Public":"legacy-child","Local":"legacy-child-local","Transient":"legacy-child-transient"}]}]}}
        """;

    private const string Reordered = """
        [{"Label":"second","machine_path":"forged-second","Transient":"forged-second","Children":[]},
        {"Label":"first","machine_path":"forged-first","Transient":"forged-first","Children":[]}]
        """;

    [Fact]
    public void Settings_and_named_config_files_persist_local_fields_not_transient_fields_at_any_list_level()
    {
        using var app = App(new Settings { Items = [First()] });
        Assert.True(Shapes.IsGenerated(typeof(Item)));
        Assert.True(app.SettingsStore.Save());
        var saved = JsonNode.Parse(File.ReadAllText(app.SettingsStore.Path!))!["settings"]!["Items"]![0]!;
        Assert.Equal("private-root", saved["machine_path"]!.GetValue<string>());
        Assert.False(saved.AsObject().ContainsKey("Transient"));
        Assert.Equal("private-child", saved["Children"]![0]!["Local"]!.GetValue<string>());
        Assert.False(saved["Children"]![0]!.AsObject().ContainsKey("Transient"));

        var configs = new ConfigStore(() => app.SettingsStore.UserRows, _folder);
        Assert.Null(configs.Save("Preset"));
        var named = JsonNode.Parse(File.ReadAllText(Path.Combine(_folder, "Preset.json")))!["settings"]!["Items"]![0]!;
        Assert.True(JsonNode.DeepEquals(saved, named));
    }

    [Fact]
    public void Loading_legacy_settings_keeps_the_wire_shape_but_never_restores_transient_fields()
    {
        using var app = App(new Settings());
        File.WriteAllText(app.SettingsStore.Path!, Legacy);
        Assert.True(app.SettingsStore.Load() > 0);
        var item = Assert.Single(app.Settings.Items);
        Assert.Equal(("legacy", "legacy-local", "transient-default"), (item.Label, item.Local, item.Transient));
        var child = Assert.Single(item.Children);
        Assert.Equal(("legacy-child", "legacy-child-local", "child-transient-default"), (child.Public, child.Local, child.Transient));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shared_code_and_bridge_snapshots_project_only_public_list_members(bool bridge)
    {
        using var app = App(new Settings { Items = [First()] });
        if (bridge)
        {
            var game = new GameSettings(app.Setup, () => { });
            var wire = Assert.Single(game.SlotsFrom(0), setting => setting.Name == nameof(Settings.Items));
            Assert.True(wire.Available);
            CheckShared(JsonNode.Parse(LaniakeaBridge.Text(wire.Value))!);
        }
        else
        {
            var sharing = new ConfigSharing(() => app.SettingsStore.UserRows, "listprivacy");
            Assert.Null(sharing.Read(sharing.ToCode(false), out var settings));
            CheckShared(settings["Items"]!);
        }

        static void CheckShared(JsonNode list)
        {
            var item = list[0]!.AsObject();
            Assert.Equal("first", item["Label"]!.GetValue<string>());
            Assert.False(item.ContainsKey("machine_path"));
            Assert.False(item.ContainsKey("Transient"));
            var child = item["Children"]![0]!.AsObject();
            Assert.Equal("shared-child", child["Public"]!.GetValue<string>());
            Assert.False(child.ContainsKey("Local"));
            Assert.False(child.ContainsKey("Transient"));
        }
    }

    [Theory]
    [InlineData("named")]
    [InlineData("code")]
    [InlineData("bridge")]
    public void Named_config_code_and_bridge_never_graft_private_state_onto_reordered_items(string route)
    {
        var first = First();
        var second = new Item { Label = "second", Local = "private-second", Transient = "transient-second" };
        using var app = App(new Settings { Items = [first, second] });
        var named = new ConfigStore(() => app.SettingsStore.UserRows, _folder);
        var config = """{"settings":{"Items":""" + Reordered + "}}";
        var game = new GameSettings(app.Setup, () => { });
        var problem = route switch
        {
            "named" => named.Apply(config),
            "code" => app.Config.FromCode(config).Problem,
            _ => game.Put(nameof(Settings.Items), Reordered),
        };
        Assert.NotNull(problem);
        Assert.Same(first, app.Settings.Items[0]);
        Assert.Same(second, app.Settings.Items[1]);
        Assert.Equal(("first", "private-root", "transient-root"), (first.Label, first.Local, first.Transient));
        Assert.Equal(("second", "private-second", "transient-second"), (second.Label, second.Local, second.Transient));
        Assert.Single(first.Children);

        const string plain = """{"settings":{"Plain":[{"Number":22}],"Toggle":true}}""";
        Assert.True(app.Config.FromCode(plain).Applied);
        Assert.Equal(22, Assert.Single(app.Settings.Plain).Number);
        Assert.True(app.Settings.Toggle);
        Assert.Null(game.Put(nameof(Settings.Plain), """[{"Number":42},{"Number":13}]"""));
        Assert.Equal([42, 13], app.Settings.Plain.Select(item => item.Number));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undo_of_a_mixed_import_does_not_restore_a_rejected_list_or_erase_its_live_edits(bool named)
    {
        var item = First();
        using var app = App(new Settings { Items = [item] });
        item.Label = "local edit before import";
        var config = """{"settings":{"Toggle":true,"Items":""" + Reordered + "}}";
        if (named)
        {
            var store = new ConfigStore(() => app.SettingsStore.UserRows, _folder, app.Setup.Changes);
            Assert.Null(store.Apply(config));
        }
        else
            Assert.True(app.Config.FromCode(config).Applied);

        Assert.True(app.Settings.Toggle);
        Assert.Same(item, Assert.Single(app.Settings.Items));
        Assert.NotNull(app.Setup.Changes.Undo());
        Assert.False(app.Settings.Toggle);
        Assert.Same(item, Assert.Single(app.Settings.Items));
        Assert.Equal(("local edit before import", "private-root", "transient-root"), (item.Label, item.Local, item.Transient));
    }

    [JsonDerivedType(typeof(ProtectedDerived), "derived")]
    public class OpenBase
    {
        [Text] public string Name = "base";
    }

    public sealed class ProtectedDerived : OpenBase
    {
        [Text, NotSaved] public string Transient = "derived-secret";
    }

    [JsonConverter(typeof(EnvelopeConverter))]
    public sealed class OpaqueEnvelope
    {
        // An ordinary DTO member, not a nested page or ListOf declaration.
        public Child Payload = new();
    }

    public sealed class EnvelopeConverter : JsonConverter<OpaqueEnvelope>
    {
        public override OpaqueEnvelope Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new() { Payload = new Child { Transient = reader.GetString()! } };

        public override void Write(Utf8JsonWriter writer, OpaqueEnvelope value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Payload.Transient);
    }

    public sealed class AmbiguousSettings
    {
        [ListOf(typeof(OpenBase))] public List<OpenBase> Variants = [new ProtectedDerived()];
        [ListOf(typeof(OpaqueEnvelope))] public List<OpaqueEnvelope> Envelopes = [new()];
        [ListOf(typeof(DynamicItem))] public List<DynamicItem> Dynamic = [new()];
        [Toggle] public bool Toggle;
    }

    public sealed class DynamicItem
    {
        [Text] public string Name = "dynamic";
        public object Payload = new Child();
    }

    [Theory]
    [InlineData(nameof(AmbiguousSettings.Variants))]
    [InlineData(nameof(AmbiguousSettings.Envelopes))]
    [InlineData(nameof(AmbiguousSettings.Dynamic))]
    public void A_restricted_opaque_polymorphic_or_untyped_payload_fails_closed(string rowName)
    {
        using var app = LaniakeaMenu.Create(new AmbiguousSettings(), new LaniakeaOptions
        {
            AutoSave = true,
            SettingsFile = Path.Combine(_folder, "previous.json"),
        });
        var rows = app.SettingsStore.UserRows.Where(row =>
            row.Member?.Name is nameof(AmbiguousSettings.Toggle) || row.Member?.Name == rowName);
        var sharing = new ConfigSharing(() => rows, "restricted");
        Assert.Null(sharing.Read(sharing.ToCode(false), out var shared));
        Assert.False(shared.ContainsKey(rowName));
        var game = new GameSettings(app.Setup, () => { });
        Assert.DoesNotContain(game.SlotsFrom(0), setting => setting.Name == rowName && setting.Available);

        // The file is still saved, without this one value: it never goes out unfiltered.
        File.WriteAllText(app.SettingsStore.Path!, """{"settings":{"Toggle":false}}""");
        Assert.True(app.SettingsStore.Save());
        var saved = JsonNode.Parse(File.ReadAllText(app.SettingsStore.Path!))!["settings"]!.AsObject();
        Assert.False(saved.ContainsKey(rowName));
        Assert.True(saved.ContainsKey(nameof(AmbiguousSettings.Toggle)));
    }

    public sealed class ScalarPayloads
    {
        [ListOf(typeof(DynamicItem))] public List<DynamicItem> Items = [new() { Payload = 42 }];
    }

    public sealed class LocalOnlyItem
    {
        [NotShared] public string Local = "local";
    }

    public sealed class RecoverySettings
    {
        [Saved] public object Untyped = new Child();
        [Saved] public List<LocalOnlyItem> Local = [new()];
        [Toggle] public bool Enabled;
    }

    [Fact]
    public void An_unfilterable_default_does_not_disable_saving_other_settings()
    {
        var path = Path.Combine(_folder, "recovery.json");
        using var app = LaniakeaMenu.Create(new RecoverySettings(), new LaniakeaOptions { AutoSave = true, SettingsFile = path });
        File.WriteAllText(path, """{"settings":{"Untyped":{"Transient":"old private data"},"Local":"future-list-format"}}""");
        var file = app.SettingsStore;
        var leftOut = new List<string>();
        file.LeftOut = leftOut.Add;
        file.Load();
        Assert.False(file.IsReadOnly);
        app.Settings.Enabled = true;
        Assert.True(file.Save(), file.Problem);
        var saved = JsonNode.Parse(File.ReadAllText(path))!["settings"]!.AsObject();
        Assert.False(saved.ContainsKey(nameof(RecoverySettings.Untyped)));
        Assert.Equal("future-list-format", saved["Local"]!.GetValue<string>());
        Assert.True(saved["Enabled"]!.GetValue<bool>());
        Assert.Contains(nameof(RecoverySettings.Untyped), leftOut);
        app.Settings.Untyped = 42;
        Assert.True(file.Save(), file.Problem);
        Assert.Equal(42, JsonNode.Parse(File.ReadAllText(path))!["settings"]!["Untyped"]!.GetValue<int>());
    }

    [Fact]
    public void Boxed_json_scalars_are_safe_for_local_save_and_public_projection()
    {
        var path = Path.Combine(_folder, "scalars.json");
        var options = new LaniakeaOptions { AutoSave = true, SettingsFile = path };
        using (var app = LaniakeaMenu.Create(new ScalarPayloads(), options))
        {
            Assert.True(app.SettingsStore.Save(), app.SettingsStore.Problem);
            var settings = JsonNode.Parse(File.ReadAllText(path))!["settings"]!;
            Assert.Equal(42, settings["Items"]![0]!["Payload"]!.GetValue<int>());
            var sharing = new ConfigSharing(() => app.SettingsStore.UserRows, "scalars");
            Assert.Null(sharing.Read(sharing.ToCode(false), out var code));
            Assert.Equal(42, code["Items"]![0]!["Payload"]!.GetValue<int>());
        }

        using var next = LaniakeaMenu.Create(new ScalarPayloads { Items = [] }, options);
        Assert.True(next.SettingsStore.Load() > 0);
        var boxed = Assert.IsType<JsonElement>(Assert.Single(next.Settings.Items).Payload);
        Assert.Equal(42, boxed.GetInt32());
    }

    public sealed class CaseTwin
    {
        [Text, JsonPropertyName("key")] public string Public = "shared-lowercase";
        [Text, NotSaved, JsonPropertyName("KEY")] public string Transient = "private-uppercase";
    }

    public sealed class Aliases
    {
        [ListOf(typeof(CaseTwin))] public List<CaseTwin> Items = [new()];
    }

    [Fact]
    public void Excluding_a_wire_name_does_not_remove_a_distinct_public_alias()
    {
        using var app = LaniakeaMenu.Create(new Aliases(), new LaniakeaOptions
            { AutoSave = true, SettingsFile = Path.Combine(_folder, "aliases.json") });
        Assert.True(app.SettingsStore.Save(), app.SettingsStore.Problem);
        var item = JsonNode.Parse(File.ReadAllText(app.SettingsStore.Path!))!["settings"]!["Items"]![0]!.AsObject();
        Assert.Equal("shared-lowercase", item["key"]!.GetValue<string>());
        Assert.False(item.ContainsKey("KEY"));

        var game = new GameSettings(app.Setup, () => { });
        var wire = Assert.Single(game.SlotsFrom(0));
        Assert.True(wire.Available);
        var shared = JsonNode.Parse(LaniakeaBridge.Text(wire.Value))![0]!.AsObject();
        Assert.Equal("shared-lowercase", shared["key"]!.GetValue<string>());
        Assert.False(shared.ContainsKey("KEY"));
    }

    [JsonConverter(typeof(FailingConverter))]
    public sealed class UnstableValue { }

    public sealed class FailingConverter : JsonConverter<UnstableValue>
    {
        internal static bool Fail;

        public override UnstableValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new();

        public override void Write(Utf8JsonWriter writer, UnstableValue value, JsonSerializerOptions options)
        {
            if (Fail) throw new JsonException("do-not-log-this-local-value");
            writer.WriteNumberValue(1);
        }
    }

    public sealed class UnstableItem
    {
        [Text, NotSaved] public string Transient = "transient";
        public UnstableValue Data = new();
    }

    public sealed class UnstableSettings
    {
        [ListOf(typeof(UnstableItem))] public List<UnstableItem> Items = [new()];
    }

    [Fact]
    public void Protected_list_codec_failure_leaves_the_list_out_and_hides_converter_detail()
    {
        using var app = LaniakeaMenu.Create(new UnstableSettings(), new LaniakeaOptions
            { AutoSave = true, SettingsFile = Path.Combine(_folder, "previous.json") });
        File.WriteAllText(app.SettingsStore.Path!, """{"settings":{"Items":[]}}""");
        FailingConverter.Fail = true;
        try
        {
            Assert.True(app.SettingsStore.Save());
            var saved = File.ReadAllText(app.SettingsStore.Path!);
            Assert.DoesNotContain("Items", saved);
            Assert.DoesNotContain("do-not-log", saved);
            var log = string.Join("\n", app.Log.Entries.Select(entry => entry.Text));
            Assert.Contains("'Items' can't be filtered safely", log);
            Assert.DoesNotContain("do-not-log", log);
        }
        finally { FailingConverter.Fail = false; }
    }

    [JsonConverter(typeof(OpaqueConverter))]
    public sealed class Opaque
    {
        [Text, NotSaved] public string Local = "opaque-secret";
    }

    public sealed class OpaqueConverter : JsonConverter<Opaque>
    {
        public override Opaque Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new() { Local = reader.GetString()! };

        public override void Write(Utf8JsonWriter writer, Opaque value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Local);
    }

    public sealed class OpaqueSettings
    {
        [ListOf(typeof(Opaque))] public List<Opaque> Items = [new()];
        [Toggle] public bool Public;
    }

    [Fact]
    public void An_opaque_converter_cannot_smuggle_an_excluded_value_into_external_data()
    {
        using var app = LaniakeaMenu.Create(new OpaqueSettings(), new LaniakeaOptions
        {
            AutoSave = true,
            SettingsFile = Path.Combine(_folder, "opaque.json"),
        });
        Assert.True(app.SettingsStore.Save());
        var file = File.ReadAllText(app.SettingsStore.Path!);
        Assert.DoesNotContain("opaque-secret", file);
        Assert.DoesNotContain(nameof(OpaqueSettings.Items), file);
        var sharing = new ConfigSharing(() => app.SettingsStore.UserRows, "opaque");
        Assert.Null(sharing.Read(sharing.ToCode(false), out var settings));
        Assert.False(settings.ContainsKey(nameof(OpaqueSettings.Items)));
        var game = new GameSettings(app.Setup, () => { });
        Assert.DoesNotContain(game.SlotsFrom(0), row => row.Name == nameof(OpaqueSettings.Items) && row.Available);
        Assert.NotNull(game.Put(nameof(OpaqueSettings.Items), """["forged-opaque"]"""));
        Assert.Equal("opaque-secret", Assert.Single(app.Settings.Items).Local);
    }
}
