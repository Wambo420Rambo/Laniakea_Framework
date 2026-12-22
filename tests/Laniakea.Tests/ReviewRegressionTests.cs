using System.Text.Json.Nodes;
using Laniakea.Configs;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ReviewRegressionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("laniakea-review-").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    public sealed class Sample
    {
        [Page("Gameplay")][Section("Player")]
        [Toggle(Hotkey = Key.F6)] public bool Enabled;
        [Slider(0, 100)] public int Strength = 10;
        [Toggle(OnChange = nameof(Update))] public bool Master;
        [Toggle] public bool Dependent;
        [Saved] public string Content = "";
        public void Update(bool value) => Dependent = value;
    }

    private LaniakeaApp<Sample> App() => LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
    {
        Title = "Review", AutoSave = true, DataDirectory = _folder, ErrorDialog = ErrorDialog.Never,
    });

    [Fact]
    public void Future_settings_are_kept_byte_for_byte_even_after_edit_and_close()
    {
        using var app = App();
        var file = app.SettingsStore;
        const string future = """{"version":3,"settings":{"Strength":80,"Future":42}}""";
        File.WriteAllText(file.Path!, future);
        file.Load();
        Assert.NotNull(file.LoadProblem);
        app.Set(s => s.Strength, 42);
        file.Tick(Environment.TickCount64 + 1000);
        file.Flush();
        Assert.False(file.Save());
        Assert.Equal(future, File.ReadAllText(file.Path!));
    }

    [Fact]
    public void Import_is_one_undo_redo_step_including_keys()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        var key = app.Setup.Model.AllRows.Single(r => r.Hotkey != null).Hotkey!;
        app.Settings.Strength = 25;
        changes.Check(ChangeReason.User);
        Assert.True(app.Config.FromCode("""{"settings":{"Strength":80,"Enabled.hotkey":"F8"}}""").Applied);
        changes.Undo();
        Assert.Equal((25, Key.F6), (app.Settings.Strength, key.Key));
        changes.Redo();
        Assert.Equal((80, Key.F8), (app.Settings.Strength, key.Key));
        changes.Undo();
        changes.Undo();
        Assert.Equal(10, app.Settings.Strength);
    }

    [Fact]
    public void OnChange_and_its_consequences_are_one_step()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        app.Settings.Master = true;
        changes.CheckAndSettle(ChangeReason.User);
        Assert.True(app.Settings.Dependent);
        Assert.Equal(1, changes.History.Count);
        changes.Undo();
        Assert.False(app.Settings.Master);
        Assert.False(app.Settings.Dependent);
        changes.Redo();
        Assert.True(app.Settings.Master && app.Settings.Dependent);
    }

    [Fact]
    public void Undo_keeps_an_independent_value_even_when_the_callback_would_overwrite_it()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        app.Set(s => s.Dependent, true);
        app.Settings.Master = true; // Its callback already sees Dependent=true.
        changes.CheckAndSettle(ChangeReason.User);
        changes.Undo();
        Assert.False(app.Settings.Master);
        Assert.True(app.Settings.Dependent);
        Assert.True(app.Snapshot().Dependent);
        Assert.Empty(changes.Check(ChangeReason.User));
        changes.Redo();
        Assert.True(app.Settings.Master && app.Settings.Dependent);
    }

    [Fact]
    public void New_edit_after_undo_never_merges_with_a_previous_drag()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        app.Settings.Strength = 25;
        changes.Check(ChangeReason.User);
        app.Settings.Enabled = true;
        changes.Check(ChangeReason.User);
        changes.Undo();
        app.Settings.Strength = 35;
        changes.Check(ChangeReason.User);
        Assert.Equal(0, changes.History.RedoCount);
        changes.Undo();
        Assert.Equal(25, app.Settings.Strength);
    }

    [Fact]
    public void Reset_restores_value_and_hotkey_together_and_cannot_merge_with_a_drag()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        var key = app.Setup.Model.AllRows.Single(r => r.Hotkey != null).Hotkey!;
        key.Key = Key.F8;
        app.Settings.Enabled = true;
        changes.Check(ChangeReason.Code);
        app.SettingsStore.Reset(0);
        changes.Undo();
        Assert.Equal((true, Key.F8), (app.Settings.Enabled, key.Key));
        app.Settings.Strength = 25;
        changes.Check(ChangeReason.Code);
        app.SettingsStore.Reset(1);
        app.Settings.Strength = 40;
        changes.Check(ChangeReason.User);
        changes.Undo();
        Assert.Equal(10, app.Settings.Strength);
    }

    [Fact]
    public void Named_config_refuses_newer_schema_without_replacing_it()
    {
        using var app = App();
        var store = new ConfigStore(() => app.Setup.Model.AllRows, _folder);
        var path = Path.Combine(_folder, "newer.json");
        const string future = """{"version":3,"settings":{"Strength":80,"Future":42}}""";
        File.WriteAllText(path, future);
        Assert.NotNull(store.Load("newer"));
        Assert.NotNull(store.SaveExisting("newer"));
        Assert.Equal(10, app.Settings.Strength);
        Assert.Equal(future, File.ReadAllText(path));
    }

    [Fact]
    public void Visible_import_preview_includes_every_edit_with_the_normalized_target_and_hotkey()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
            { ConfigsPage = true, DataDirectory = _folder });
        var pages = app.Setup.Pages!;
        pages.ReadConfigCode("""{"settings":{"Strength":999,"Master":true,"Dependent":true,"Enabled":true,"Enabled.hotkey":"F8","Content":"Berlin","Unknown":42}}""");
        Assert.True(pages.ImportPending);
        Assert.Equal(6, pages.ImportSummary.Length);
        Assert.Contains(pages.ImportSummary, text => text.Contains("10 → 100"));
        Assert.Contains(pages.ImportSummary, text => text.Contains("F6 → F8"));
        Assert.Equal(10, app.Settings.Strength);
        pages.ApplyImport();
        Assert.Equal(100, app.Settings.Strength);
        Assert.Equal(1, app.Setup.Changes.History.Count);
        Assert.False(pages.ImportPending);
    }

    [Fact]
    public void Hotkey_only_import_is_previewed_and_counted()
    {
        using var app = App();
        const string json = """{"settings":{"Enabled.hotkey":"F8"}}""";
        Assert.Single(app.Config.Preview(json));
        Assert.True(app.Config.FromCode(json).Applied);
        Assert.Empty(app.Config.Preview(json));
        var store = new ConfigStore(() => app.Setup.Model.AllRows, _folder);
        Assert.Null(store.Apply(json.Replace("F8", "F9")));
        Assert.Equal(Key.F9, app.Setup.Model.AllRows.Single(r => r.Hotkey != null).Hotkey!.Key);
    }

    [Theory]
    [InlineData("""{"settings":{"MissingField":1}}""")]
    [InlineData("""{"settings":{"Strength":"invalid"}}""")]
    [InlineData("""{"settings":{"Enabled.hotkey":"BadKey"}}""")]
    public void No_valid_fields_is_not_success(string text)
    {
        using var app = App();
        Assert.Empty(app.Config.Preview(text));
        Assert.False(app.Config.FromCode(text).Applied);
        Assert.Equal(0, app.Version);
    }

    [Fact]
    public void Preview_compares_normalized_values_without_changing_live_settings()
    {
        using var app = App();
        app.Set(s => s.Strength, 100);
        var text = """{"settings":{"Strength":999,"Enabled":true}}""";
        Assert.Equal(["Enabled"], app.Config.Preview(text));
        Assert.False(app.Settings.Enabled);
        Assert.True(app.Config.FromCode(text).Applied);
        Assert.Equal(100, app.Settings.Strength);
        Assert.True(app.Settings.Enabled);
    }

    [Fact]
    public void Oversize_code_is_never_exported_even_if_compressible()
    {
        using var app = App();
        app.Settings.Content = new string('a', 1_100_000);
        Assert.Throws<InvalidOperationException>(() => app.Config.ToCode());
        var bytes = new byte[95_000];
        new Random(12).NextBytes(bytes);
        app.Settings.Content = Convert.ToBase64String(bytes);
        Assert.Throws<InvalidOperationException>(() => app.Config.ToCode());
    }

    [Fact]
    public void Oversize_writes_preserve_readable_files()
    {
        using var app = App();
        var store = new ConfigStore(() => app.Setup.Model.AllRows, _folder);
        Assert.Null(store.Save("good"));
        Assert.True(app.SettingsStore.Save());
        app.Settings.Content = new string('a', 4_300_000);
        Assert.NotNull(store.SaveExisting("good"));
        Assert.Null(store.Load("good"));
        Assert.Empty(app.Settings.Content);
        app.Settings.Content = new string('a', 17_000_000);
        Assert.False(app.SettingsStore.Save());
        Assert.NotNull(app.SettingsStore.Problem);
        Assert.True(app.SettingsStore.Load() > 0);
        Assert.Empty(app.Settings.Content);
    }

    [Fact]
    public void Save_status_distinguishes_dirty_busy_and_confirmed()
    {
        using var gate = new ManualResetEventSlim();
        var writer = new BackgroundWriter((_, _) => gate.Wait());
        var file = new SettingsFile(MenuModel.Build(new Sample()), Path.Combine(_folder, "a.json"), null, writer: writer);
        Assert.Equal("No file yet", file.Status);
        file.MarkChanged(0);
        Assert.Equal("Changed", file.Status);
        file.Tick(500);
        try { Assert.Equal("Saving", file.Status); }
        finally { gate.Set(); }
        Assert.True(file.WaitForWrites());
        Assert.Equal("Saved", file.Status);
    }

    [Fact]
    public void Identical_sets_do_not_dirty_a_saved_menu()
    {
        using var app = App();
        app.Set(s => s.Strength, 75);
        app.SettingsStore.Flush();
        app.Set(s => s.Strength, 75);
        Assert.Equal("Saved", app.SettingsStore.Status);
    }

    [Fact]
    public void Continuous_changes_cannot_defer_autosave_forever()
    {
        using var app = App();
        var file = app.SettingsStore;
        for (var now = 0; now <= SettingsFile.MaxDelayMilliseconds; now += 100)
        {
            file.MarkChanged(now);
            file.Tick(now);
        }
        Assert.True(file.WaitForWrites());
        Assert.True(File.Exists(file.Path));
    }

    [Fact]
    public void Failed_copy_reports_failure_without_claiming_success()
    {
        Assert.False(Builtin.MenuPages.CopyCode(() => "code", _ => false));
        Assert.False(Builtin.MenuPages.CopyCode(() => throw new InvalidOperationException("too big"), _ => true));
    }

    [Fact]
    public void Delete_failure_keeps_active_config_and_shortcuts()
    {
        using var app = App();
        Directory.CreateDirectory(Path.Combine(_folder, "locked.json"));
        var configs = new ConfigList(new ConfigStore(() => app.Setup.Model.AllRows, _folder))
            { Active = "locked", Autoload = "locked" };
        configs.Hotkeys["locked"] = Key.F5;
        Assert.NotNull(ConfigsControl.Delete(configs, "locked"));
        Assert.Equal(("locked", "locked", Key.F5), (configs.Active, configs.Autoload, configs.Hotkeys["locked"]));
    }

    [Fact]
    public void Overwrite_confirmation_is_bound_to_the_actual_target_and_expires()
    {
        var control = new ConfigsControl();
        Assert.False(control.ConfirmOverwrite("first", 1));
        Assert.False(control.ConfirmOverwrite("other", 2));
        Assert.False(control.ConfirmOverwrite("other", 4000));
        Assert.True(control.ConfirmOverwrite("other", 4100));
        Assert.False(control.ConfirmOverwrite("other", 4200));
    }

    [Fact]
    public void Throwing_subscriber_does_not_block_Watch()
    {
        using var app = App();
        var seen = 0;
        app.Changed += _ => throw new InvalidOperationException("fault");
        using var watch = app.Watch(s => s.Strength, v => seen = v);
        app.Set(s => s.Strength, 42);
        Assert.Equal(42, seen);
    }

    [Fact]
    public void Copying_scalar_snapshot_fields_reuses_typed_accessors_without_per_field_allocations()
    {
        using var app = App();
        var rows = app.Setup.Model.AllRows.Where(row => row.Saved).Select(ChangeSlot.For).ToArray();
        var target = new Sample();
        app.Settings.Strength = 93;
        foreach (var slot in rows) Assert.True(slot.CopyScalar(target));
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; ++i)
            foreach (var slot in rows) slot.CopyScalar(target);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.Equal(0, bytes);
        Assert.Equal(93, target.Strength);
    }

    [Fact]
    public void Snapshot_refreshes_before_the_next_read_and_does_not_mutate_a_prior_copy()
    {
        using var app = App();
        var changes = app.Setup.Changes;
        var old = (Sample)changes.Snapshot();
        app.Set(s => s.Strength, 75);
        changes.RefreshSnapshot();
        app.Set(s => s.Strength, 76);
        for (var i = 0; i < 70; i++) changes.RefreshSnapshot();
        Assert.Equal(10, old.Strength);
        Assert.Equal(76, ((Sample)changes.Snapshot()).Strength);
    }

    [Fact]
    public void Reserved_hotkeys_cannot_enter_via_config_or_settings()
    {
        using var app = App();
        var rows = app.Setup.Model.AllRows;
        const string text = """{"settings":{"Enabled.hotkey":"Insert"}}""";
        Assert.Empty(app.Config.Preview(text));
        Assert.False(app.Config.FromCode(text).Applied);
        Assert.Equal(0, SettingsJson.Read(rows, new JsonObject { ["Enabled.hotkey"] = "Insert" }));
        Assert.Equal(Key.F6, rows.Single(r => r.Member?.Name == "Enabled").Hotkey!.Key);
    }

    public sealed class Buttons
    {
        [Button("Run", Hotkey = Key.F5)] public void Run() { }
    }

    [Fact]
    public void Button_hotkeys_round_trip_only_when_sharing_keys()
    {
        using var app = LaniakeaMenu.Create(new Buttons(), new LaniakeaOptions { AutoSave = false, DataDirectory = _folder });
        var code = app.Config.ToCode(includeKeys: true);
        Assert.Throws<InvalidOperationException>(() => app.Config.ToCode());
        var key = app.Setup.Model.AllRows.Single(row => row.Member?.Name == "Run").Hotkey!;
        key.Key = Key.F6;
        app.Setup.Changes.Check(ChangeReason.User);
        Assert.Contains("hotkey", Assert.Single(app.Config.Preview(code)));
        app.Config.FromCode(code);
        Assert.Equal(Key.F5, key.Key);
        app.Setup.Changes.Undo();
        Assert.Equal(Key.F6, key.Key);
    }

    [Fact]
    public void Bridge_is_disposed_even_when_the_menu_never_started()
    {
        using var app = App();
        using var bridge = app.OpenBridge("test" + Guid.NewGuid().ToString("N"));
        app.Dispose();
        Assert.False(bridge.IsAlive);
    }

    [Fact]
    public void Draining_a_self_repeating_callback_has_a_real_limit()
    {
        var life = new AppLifecycle(new object(), "bounded", singleInstance: false);
        life.Begin();
        try
        {
            var runs = 0;
            void Repeat() { if (++runs < 5000) life.TryQueue(Repeat); }
            life.TryQueue(Repeat);
            var errors = new List<Exception>();
            life.Drain(errors.Add);
            Assert.Contains("Discarded", Assert.Single(errors).Message);
            Assert.InRange(runs, 1, AppLifecycle.MaxDrainRounds + 1);
            Assert.Empty(life.Posted);
        }
        finally { life.Close(); }
    }

    [Theory]
    [InlineData("1e2")]
    [InlineData("1x2")]
    [InlineData("1 ms 2")]
    [InlineData("50%%")]
    public void Slider_never_concatenates_unrelated_digits(string input)
    {
        Assert.False(new SliderRange(0, 100, 1, null, "ms").TryParse(input, out _));
    }

    [Fact]
    public void Calendar_stops_before_an_unrepresentable_month()
    {
        Assert.False(DateControl.CanMove(DateOnly.MinValue, -1));
        Assert.False(DateControl.CanMove(new DateOnly(9999, 12, 1), 1));
        Assert.True(DateControl.CanMove(new DateOnly(2026, 12, 1), 1));
    }

    [Fact]
    public void Unreadable_rows_and_hotkeys_survive_unrelated_saves_but_yield_to_edits()
    {
        var path = Path.Combine(_folder, "settings.json");
        var sample = new Sample();
        var model = MenuModel.Build(sample);
        var file = new SettingsFile(model, path, () => new Sample());
        var warnings = new List<string>();
        file.Values.Unreadable = warnings.Add;
        File.WriteAllText(path, """{"settings":{"Strength":"future","Content":{"next":1},"Enabled.hotkey":"FutureKey"}}""");
        file.Load();
        Assert.Equal(3, warnings.Count);
        sample.Enabled = true;
        Assert.True(file.Save());
        JsonNode Read() => JsonNode.Parse(File.ReadAllText(path))!["settings"]!;
        Assert.Equal("future", Read()["Strength"]!.GetValue<string>());
        Assert.Equal(1, Read()["Content"]!["next"]!.GetValue<int>());
        Assert.Equal("FutureKey", Read()["Enabled.hotkey"]!.GetValue<string>());
        sample.Content = "changed";
        sample.Strength = 30;
        Assert.True(file.Save());
        Assert.Equal("changed", Read()["Content"]!.GetValue<string>());
        Assert.Equal(30, Read()["Strength"]!.GetValue<int>());
        file.Reset(10);
        Assert.True(file.Save());
        Assert.Equal("F6", Read()["Enabled.hotkey"]!.GetValue<string>());
    }

    [Fact]
    public void Unreadable_values_and_hotkeys_yield_to_edits_even_when_reverted_before_saving()
    {
        using var app = App();
        var file = app.SettingsStore;
        File.WriteAllText(file.Path!, """{"settings":{"Strength":"future","Enabled.hotkey":"FutureKey"}}""");
        file.Load();
        var changes = app.Setup.Changes;
        var hotkey = app.Setup.Model.AllRows.Single(row => row.Hotkey != null).Hotkey!;
        app.Settings.Strength = 30;
        hotkey.Key = Key.F8;
        Assert.Equal(2, changes.CheckAndSettle(ChangeReason.User).Count);
        app.Settings.Strength = 10;
        hotkey.Key = Key.F6;
        Assert.Equal(2, changes.CheckAndSettle(ChangeReason.User).Count);
        Assert.True(file.Save());
        var saved = JsonNode.Parse(File.ReadAllText(file.Path!))!["settings"]!;
        Assert.Equal(10, saved["Strength"]!.GetValue<int>());
        Assert.Equal("F6", saved["Enabled.hotkey"]!.GetValue<string>());
    }

    [Fact]
    public void Backup_keeps_only_the_previous_published_settings()
    {
        var path = Path.Combine(_folder, "settings.json");
        var backup = path + ".laniakea.bak";
        var writer = new BackgroundWriter { KeepPrevious = true };
        Assert.True(writer.Write(path, "one", SettingsFile.CloseWait));
        Assert.False(File.Exists(backup));
        Assert.True(writer.Write(path, "two", SettingsFile.CloseWait));
        Assert.Equal("one", File.ReadAllText(backup));
        Assert.True(writer.Write(path, "three", SettingsFile.CloseWait));
        Assert.Equal("two", File.ReadAllText(backup));
        Assert.Equal("three", File.ReadAllText(path));
    }

    [Fact]
    public void Delete_refuses_new_content_under_the_confirmed_filename()
    {
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() => model.AllRows, _folder);
        var list = new ConfigList(store) { Active = "Build", Autoload = "Build" };
        Assert.Null(store.Save("Build"));
        var revision = store.Revision("Build");
        var path = Path.Combine(_folder, "Build.json");
        const string replacement = """{"settings":{"Enabled":true}}""";
        File.WriteAllText(path, replacement);
        Assert.NotNull(ConfigsControl.Delete(list, "Build", revision));
        Assert.Equal(replacement, File.ReadAllText(path));
        Assert.Equal("Build", list.Active);
        Assert.Equal("Build", list.Autoload);
        Assert.Null(ConfigsControl.Delete(list, "Build", store.Revision("Build")));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Published_share_example_previews_then_applies_in_the_matching_menu()
    {
        const string code = "CFG1-Guide17-iw6AeyJFbmFibGVkIjp0cnVlLCJTdHJlbmd0aCI6NzV9Aw-679ab224";
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
            { ConfigsPage = true, DataDirectory = _folder, Identity = new RuntimeIdentity { AppId = "Guide17" } });
        var pages = app.Setup.Pages!;
        pages.ReadConfigCode(code);
        Assert.Equal(2, pages.ImportSummary.Length);
        pages.CancelImport();
        Assert.Equal(10, app.Settings.Strength);
        Assert.False(app.Settings.Enabled);
        pages.ReadConfigCode(code);
        pages.ApplyImport();
        Assert.Equal(75, app.Settings.Strength);
        Assert.True(app.Settings.Enabled);
    }

    [Fact]
    public void Stale_preview_cancels_the_whole_import_before_any_edit()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
            { ConfigsPage = true, DataDirectory = _folder });
        var pages = app.Setup.Pages!;
        pages.ReadConfigCode("""{"settings":{"Enabled":true,"Strength":90}}""");
        Assert.True(pages.ImportPending);
        app.Settings.Strength = 50;
        pages.ApplyImport();
        Assert.False(pages.ImportPending);
        Assert.False(app.Settings.Enabled);
        Assert.Equal(50, app.Settings.Strength);
    }
}
