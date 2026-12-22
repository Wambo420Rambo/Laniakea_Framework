using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Configs;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Lists, change tracking, the settings file and config codes.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ListAndSaveEdgeCaseTests : IDisposable
{
    public enum ByteMode : byte { Off, On }

    public sealed class Item
    {
        [Slider(0, 100)] public float X;
        [Dropdown] public ByteMode Mode;
        [ListOf(typeof(Inner))] public List<Inner> Inside = [];
    }

    public sealed class Inner
    {
        [Number(0, 10)] public int N;
    }

    private sealed class WithList
    {
        [ListOf(typeof(Item))] public List<Item> Items = [new()];
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-auditmodel-{Guid.NewGuid():N}");
    private string FilePath => Path.Combine(_folder, "s.json");

    public ListAndSaveEdgeCaseTests()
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

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private LaniakeaApp<T> App<T>(T settings) where T : class => LaniakeaMenu.Create(settings, new LaniakeaOptions
    {
        Title = "auditmodel-" + Guid.NewGuid().ToString("N"),
        ConfigsPage = false,
        ThemePage = false,
        ErrorDialog = ErrorDialog.Never,
        AutoSave = true, SettingsFile = FilePath,
    });

    // N7: values inside list items are kept in range when the file loads.
    [Fact]
    public void List_item_values_are_sanitized_when_the_file_loads()
    {
        var settings = new WithList();
        var model = MenuModel.Build(settings);
        File.WriteAllText(FilePath, """{"settings":{"Items":[{"X":500,"Mode":7,"Inside":[{"N":99}]}]}}""");
        new SettingsFile(model, FilePath, null).Load();
        var item = Assert.Single(settings.Items);
        Assert.Equal(100f, item.X);
        Assert.Equal(ByteMode.Off, item.Mode);
        Assert.Equal(10, Assert.Single(item.Inside).N);
    }

    // N7: Set(Action) and a config code keep list items in range too.
    [Fact]
    public void List_item_values_are_sanitized_after_Set_and_a_config_code()
    {
        var settings = new WithList();
        using var app = App(settings);
        app.Set(s => s.Items[0].X = 500);
        Assert.Equal(100f, settings.Items[0].X);

        var sharing = new ConfigSharing(() => app.Setup.Model.AllRows, "audit");
        var import = sharing.Prepare(JsonNode.Parse("""{"Items":[{"X":-5,"Mode":"On"}]}""")!.AsObject());
        sharing.Apply(import);
        Assert.Equal(0f, settings.Items[0].X);
        Assert.Equal(ByteMode.On, settings.Items[0].Mode);
    }

    private (LaniakeaApp<WithList> App, WithList Settings, LaniakeaFrame Frame, Row Leaf) ListApp()
    {
        var settings = new WithList();
        var app = App(settings);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var list = app.Setup.Model.AllRows.Select(row => row.Control).OfType<ListControl<Item>>().Single();
        list.OpenAll();
        Frame(frame);
        Frame(frame);
        var leaf = list.ItemRows.Single(row => row.Member?.Name == nameof(Item.X));
        return (app, settings, frame, leaf);
    }

    // N8: a right-click reset on a list item's row resets it against a new item, not the settings root.
    [Fact]
    public void Resetting_a_list_item_row_puts_back_the_items_default()
    {
        var (app, settings, frame, leaf) = ListApp();
        using var _ = app;
        settings.Items[0].X = 25;
        app.Setup.Changes.Check(ChangeReason.User, [leaf]);
        Assert.True(app.Setup.Changes.ResetRow(leaf));
        Assert.Equal(0f, settings.Items[0].X);
    }

    // N9: after an item edit was reported, a full check doesn't report the whole list again.
    [Fact]
    public void A_full_check_after_an_item_edit_reports_nothing_more()
    {
        var (app, settings, frame, leaf) = ListApp();
        using var _ = app;
        settings.Items[0].X = 25;
        var first = app.Setup.Changes.Check(ChangeReason.User, [leaf]);
        Assert.Equal(nameof(Item.X), Assert.Single(first).Name);
        Assert.Empty(app.Setup.Changes.Check(ChangeReason.User));
    }

    // Review V8: settling the list after an item edit must not swallow a change the check didn't look at.
    [Fact]
    public void An_item_edit_does_not_swallow_an_item_added_by_code()
    {
        var (app, settings, frame, leaf) = ListApp();
        using var _ = app;
        settings.Items.Add(new Item { X = 7 }); // straight into the object, past Set
        settings.Items[0].X = 25;
        Assert.Equal(nameof(Item.X), Assert.Single(app.Setup.Changes.Check(ChangeReason.User, [leaf])).Name);
        Assert.Contains(app.Setup.Changes.Check(ChangeReason.User), change => change.Name == nameof(WithList.Items));
    }

    [Fact]
    public void An_item_edit_does_not_swallow_a_change_to_another_member_of_the_list()
    {
        var (app, settings, frame, leaf) = ListApp();
        using var _ = app;
        settings.Items[0].Inside.Add(new Inner { N = 3 }); // the nested list has no row of its own yet
        settings.Items[0].X = 25;
        Assert.Equal(nameof(Item.X), Assert.Single(app.Setup.Changes.Check(ChangeReason.User, [leaf])).Name);
        Assert.NotEmpty(app.Setup.Changes.Check(ChangeReason.User));
    }

    private sealed class Nullable
    {
        [Picture] public string? Background = "old.png";
        [Saved] public float? Ratio;
        [Saved] public int? Count;
        [Label] public string Status => "Ready";
        [Progress(0, 1)] public float Done => 0.5f;
    }

    // N11: an explicit null in the file loads as null, and Reset can restore a null default.
    [Fact]
    public void An_explicit_null_in_the_file_is_loaded()
    {
        var saved = new Nullable { Background = null };
        Assert.True(new SettingsFile(MenuModel.Build(saved), FilePath, null).Save());
        Assert.Contains("\"Background\": null", File.ReadAllText(FilePath));

        var fresh = new Nullable();
        new SettingsFile(MenuModel.Build(fresh), FilePath, null).Load();
        Assert.Null(fresh.Background);

        var withDefault = new Nullable { Ratio = 2f };
        var file = new SettingsFile(MenuModel.Build(withDefault), FilePath, () => new Nullable { Background = null });
        file.Reset(0);
        Assert.Null(withDefault.Background);
        Assert.Null(withDefault.Ratio);
    }

    // N19: a read-only row can't be set; the documented ArgumentException says so.
    [Fact]
    public void Setting_a_read_only_row_is_an_argument_error()
    {
        using var app = App(new Nullable());
        Assert.Throws<ArgumentException>(() => app.Set("Status", "x"));
        Assert.Throws<ArgumentException>(() => app.Set(s => s.Status, "x"));
        Assert.Throws<ArgumentException>(() => app.Setting(s => s.Status).Set("x"));
        Assert.Throws<ArgumentException>(() => app.Set("Done", 0.9f));
        Assert.Throws<ArgumentException>(() => app.Set(s => s.Done, 0.9f));
        app.Attach(new FakeBackend());
        Assert.Throws<ArgumentException>(() => app.Set("Done", 0.9f));
    }

    // N23: a number converts into a nullable number member.
    [Fact]
    public void Set_by_name_converts_numbers_into_nullable_members()
    {
        var settings = new Nullable();
        using var app = App(settings);
        app.Set("Ratio", 1);
        app.Set("Count", 5L);
        Assert.Equal(1f, settings.Ratio);
        Assert.Equal(5, settings.Count);
    }

    // N26: values from the file whose Saved<T> was never made stay in the file.
    [Fact]
    public void Loaded_values_without_a_Saved_survive_the_next_save()
    {
        File.WriteAllText(FilePath, """{"settings":{},"values":{"later":7}}""");
        var file = new SettingsFile(MenuModel.Build(new WithList()), FilePath, null);
        file.Load();
        Assert.True(file.Save());
        Assert.Equal(7, JsonNode.Parse(File.ReadAllText(FilePath))!["values"]!["later"]!.GetValue<int>());
    }

    private sealed class Chain
    {
        [Slider(0, 10)] public float B;
        [Slider(0, 10, OnChange = nameof(OnA))] public float A;
        public void OnA() => B = A;
    }

    // N32: an OnChange side effect during load is part of the load, not a later user change.
    [Fact]
    public void Load_settles_OnChange_side_effects()
    {
        File.WriteAllText(FilePath, """{"settings":{"A":5}}""");
        var settings = new Chain();
        var model = MenuModel.Build(settings);
        var changes = new ChangeTracker(model.AllRows, () => new Chain());
        var loaded = new List<SettingChange>();
        changes.Changed += loaded.Add;
        new SettingsFile(model, FilePath, null, changes).Load();
        Assert.Equal(5f, settings.B);
        Assert.All(loaded, change => Assert.Equal(ChangeReason.Load, change.Reason));
        Assert.Contains(loaded, change => change.Name == nameof(Chain.B));
        Assert.Empty(changes.Check(ChangeReason.User));
    }

    public sealed class KeyItem
    {
        [Text] public string Name = "a";
        [Keybind] public Bind Key = new(Laniakea.Key.None, BindMode.Hold);
    }

    private sealed class WithKeys
    {
        [ListOf(typeof(KeyItem))] public List<KeyItem> Items = [new() { Key = new Bind(Laniakea.Key.F, BindMode.Toggle) }];
    }

    // N30: a code without keys doesn't wipe the keybinds of list items.
    [Fact]
    public void A_code_without_keys_keeps_list_item_keybinds()
    {
        var settings = new WithKeys();
        var model = MenuModel.Build(settings);
        var sharing = new ConfigSharing(() => model.AllRows, "audit");
        var code = sharing.ToCode(includeKeys: false);
        Assert.Null(sharing.Read(code, out var json));
        settings.Items[0].Name = "changed";
        var import = sharing.Prepare(json);
        sharing.Apply(import);
        Assert.Equal(Laniakea.Key.F, settings.Items[0].Key.Key);
        Assert.Contains(import.BlockedLists, row => row.Member!.Name == nameof(WithKeys.Items));
    }

    private sealed class HotkeyNotSaved
    {
        [Toggle(Hotkey = Key.F1), NotSaved] public bool Immortal;
    }

    // N31: a [NotSaved] row's hotkey is still saved and loaded, as documented.
    [Fact]
    public void A_not_saved_rows_hotkey_is_saved_and_loaded()
    {
        var settings = new HotkeyNotSaved();
        var model = MenuModel.Build(settings);
        model.AllRows.Single(row => row.Hotkey is not null).Hotkey!.Key = Key.F2;
        Assert.True(new SettingsFile(model, FilePath, null).Save());

        var fresh = MenuModel.Build(new HotkeyNotSaved());
        new SettingsFile(fresh, FilePath, null).Load();
        Assert.Equal(Key.F2, fresh.AllRows.Single(row => row.Hotkey is not null).Hotkey!.Key);
        Assert.DoesNotContain("\"Immortal\":", File.ReadAllText(FilePath));
    }

    public sealed class Dto
    {
        public string Name = "n";
        [NotSaved] public string Secret = "s";
        [NotShared] public string Local = "l";
    }

    private sealed class SavedList
    {
        [Saved] public List<Dto> Items = [new() { Secret = "token", Local = "C:/me" }];
    }

    // N33: [Saved] lists respect [NotSaved] and [NotShared] on item fields, like [ListOf].
    [Fact]
    public void Saved_lists_keep_excluded_item_fields_out()
    {
        var model = MenuModel.Build(new SavedList());
        Assert.True(new SettingsFile(model, FilePath, null).Save());
        var file = File.ReadAllText(FilePath);
        Assert.DoesNotContain("token", file);
        Assert.Contains("C:/me", file);

        var code = SettingsJson.Write(model.AllRows, hotkeys: false, shareLists: true).ToJsonString();
        Assert.DoesNotContain("token", code);
        Assert.DoesNotContain("C:/me", code);

        File.WriteAllText(FilePath, """{"settings":{"Items":[{"Name":"x","Secret":"planted"}]}}""");
        var loaded = new SavedList();
        new SettingsFile(MenuModel.Build(loaded), FilePath, null).Load();
        Assert.Equal("x", loaded.Items[0].Name);
        Assert.Equal("s", loaded.Items[0].Secret);
    }

    public sealed class WriteOnly
    {
        public string Label { set { } }
    }

    // N35: a TitleFrom member that can't be read is refused at start, not on the first item.
    [Fact]
    public void A_write_only_TitleFrom_is_refused_at_start() =>
        Assert.Throws<NotSupportedException>(() =>
            new ListOfAttribute(typeof(WriteOnly)) { TitleFrom = nameof(WriteOnly.Label) }.CreateControl(typeof(List<WriteOnly>)));

    private sealed class SavedListAndFov
    {
        [Saved] public List<Dto> Items = [new() { Secret = "token", Local = "C:/me" }];
        [Slider(1, 179)] public float Fov = 90;
    }

    // One unreadable protected value is left out; it no longer stops every other setting from saving.
    [Fact]
    public void An_unreadable_protected_payload_is_left_out_and_the_rest_still_saves()
    {
        var settings = new SavedListAndFov();
        var file = new SettingsFile(MenuModel.Build(settings), FilePath, null);
        var leftOut = new List<string>();
        file.LeftOut = leftOut.Add;
        File.WriteAllText(FilePath, """{"settings":{"Items":{"Secret":"stale"},"Fov":80}}""");
        file.Load();
        settings.Fov = 100;
        Assert.True(file.Save());
        Assert.True(file.Save()); // logged once, not on every save
        var first = File.ReadAllText(FilePath);
        Assert.Contains("100", first);
        Assert.DoesNotContain("Items", first);
        Assert.DoesNotContain("stale", first);
        Assert.Equal(["Items"], leftOut);
        settings.Items[0].Name = "repaired";
        Assert.True(file.Save());
        var saved = File.ReadAllText(FilePath);
        Assert.Contains("repaired", saved);
        Assert.DoesNotContain("Secret", saved);
        Assert.DoesNotContain("stale", saved);
    }

    private sealed class UntypedSaved
    {
        [Saved] public List<object> Items = [new Dto()];
    }

    [Fact]
    public void Untyped_saved_dtos_cannot_bypass_field_exclusions()
    {
        var model = MenuModel.Build(new UntypedSaved());
        var code = SettingsJson.Write(model.AllRows, hotkeys: false, shareLists: true);
        Assert.False(code.ContainsKey("Items"));
        const string original = """{"settings":{}}""";
        File.WriteAllText(FilePath, original);
        var file = new SettingsFile(model, FilePath, null);
        var leftOut = new List<string>();
        file.LeftOut = leftOut.Add;
        file.Load();
        Assert.True(file.Save()); // the value that can't be filtered is left out, not the whole file
        Assert.False(JsonNode.Parse(File.ReadAllText(FilePath))!["settings"]!.AsObject().ContainsKey("Items"));
        Assert.Equal(["Items"], leftOut);
    }

    private sealed class EmptyText
    {
        [Text] public string? Nickname;
        [Text] public string Motto = "hi";
    }

    // An empty [Text] field is saved as null. Loading it back is not an unreadable value.
    [Fact]
    public void A_null_text_field_loads_back_without_a_warning()
    {
        Assert.True(new SettingsFile(MenuModel.Build(new EmptyText()), FilePath, null).Save());
        Assert.Contains("\"Nickname\": null", File.ReadAllText(FilePath));
        var warnings = new List<string>();
        var loaded = new EmptyText();
        var file = new SettingsFile(MenuModel.Build(loaded), FilePath, null);
        file.Values.Unreadable = warnings.Add;
        Assert.Equal(2, file.Load());
        Assert.Empty(warnings);
        Assert.Null(loaded.Nickname);

        // A null where the field has a value still keeps that value, and is reported.
        File.WriteAllText(FilePath, """{"settings":{"Motto":null}}""");
        file.Load();
        Assert.Equal("hi", loaded.Motto);
        Assert.Equal(["Motto"], warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invalid_saved_values_survive_other_edits_until_explicitly_replaced(bool early)
    {
        var warnings = new List<string>();
        var values = new SavedValues { Unreadable = warnings.Add };
        if (early) values.Get("bad", 7);
        var original = JsonNode.Parse("""{"bad":{"future":1},"empty":null,"ok":2}""")!.AsObject();
        values.Read(original);
        var bad = values.Get("bad", 7);
        var empty = values.Get("empty", 4);
        var ok = values.Get("ok", 1);
        Assert.Equal(2, ok.Value);
        ok.Value = 3;
        var written = values.Write();
        Assert.True(JsonNode.DeepEquals(original["bad"], written["bad"]));
        Assert.True(written.ContainsKey("empty"));
        Assert.Null(written["empty"]);
        Assert.Equal(3, written["ok"]!.GetValue<int>());
        Assert.Equal(2, warnings.Count);
        bad.Value = 7;
        empty.Value = 4;
        Assert.Equal(7, values.Write()["bad"]!.GetValue<int>());
        Assert.Equal(4, values.Write()["empty"]!.GetValue<int>());
    }

    [System.Text.Json.Serialization.JsonConverter(typeof(ThrowingSavedConverter))]
    public sealed record ThrowingSavedValue(int Number);

    public sealed class ThrowingSavedConverter : System.Text.Json.Serialization.JsonConverter<ThrowingSavedValue>
    {
        public override ThrowingSavedValue Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
            => throw new ArgumentException("A custom converter could not read this value.");

        public override void Write(System.Text.Json.Utf8JsonWriter writer, ThrowingSavedValue value, System.Text.Json.JsonSerializerOptions options)
            => writer.WriteNumberValue(value.Number);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Throwing_saved_value_converter_does_not_break_other_settings(bool early)
    {
        var warnings = new List<string>();
        var values = new SavedValues { Unreadable = warnings.Add };
        var fallback = new ThrowingSavedValue(7);
        if (early) values.Get("bad", fallback);
        var original = JsonNode.Parse("""{"bad":{"future":1},"ok":2}""")!.AsObject();
        values.Read(original);
        var bad = values.Get("bad", fallback);
        Assert.Equal(fallback, bad.Value);
        Assert.Equal(2, values.Get("ok", 1).Value);
        Assert.Equal(["bad"], warnings);
        Assert.True(JsonNode.DeepEquals(original["bad"], values.Write()["bad"]));
        bad.Value = new ThrowingSavedValue(8);
        Assert.Equal(8, values.Write()["bad"]!.GetValue<int>());
    }
}
