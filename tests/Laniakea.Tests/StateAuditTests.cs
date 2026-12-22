using System.Reflection;
using System.Text.Json.Nodes;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Theming;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class StateAuditTests : IDisposable
{
    private sealed class Sample
    {
        [Slider(0, 100)] public int Speed = 5;
        [Toggle] public bool Flag;
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("LaniakeaStateAudit-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LaniakeaOptions Options() => new()
    {
        Title = "audit-" + Guid.NewGuid().ToString("N"),
        DataDirectory = _folder,
        ConfigsFolder = _folder,
        AutoSave = true,
        SettingsFile = Path.Combine(_folder, "state.json"),
        ErrorDialog = ErrorDialog.Never,
    };

    [Fact]
    public void A_read_lock_that_allows_rename_must_not_move_healthy_settings()
    {
        var path = Path.Combine(_folder, "healthy.json");
        File.WriteAllText(path, """{"settings":{"Speed":77}}""");
        var original = File.ReadAllBytes(path);
        var sample = new Sample();
        var file = new SettingsFile(MenuModel.Build(sample), path, null);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Delete))
            Assert.Equal(0, file.Load());
        Assert.True(file.IsReadOnly);
        Assert.NotNull(file.LoadProblem);
        Assert.Null(file.BrokenCopy);
        sample.Speed = 44;
        file.MarkChanged(0);
        file.Flush();
        Assert.False(file.Save());
        Assert.Equal(original, File.ReadAllBytes(path));
        var restarted = new SettingsFile(MenuModel.Build(sample), path, null);
        Assert.Equal(1, restarted.Load());
        Assert.Equal(77, sample.Speed);
        Assert.False(restarted.IsReadOnly);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_second_config_writer_cannot_lose_its_update_during_serialization(int version)
    {
        var path = Path.Combine(_folder, "Race.json");
        File.WriteAllText(path, """{"version":1,"settings":{"Speed":1}}""");
        var first = MenuModel.Build(new Sample());
        var second = MenuModel.Build(new Sample { Speed = 77 });
        var winner = new ConfigStore(() => second.AllRows, _folder) { Version = version };
        var stale = new ConfigStore(() =>
        {
            Assert.Null(winner.SaveExisting("Race"));
            return first.AllRows;
        }, _folder);
        Assert.NotNull(stale.SaveExisting("Race"));
        var result = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(version, result["version"]!.GetValue<int>());
        Assert.Equal(77, result["settings"]!["Speed"]!.GetValue<int>());
        Assert.False(File.Exists(path + ".lock"));
    }

    [Fact]
    public void A_busy_config_refuses_replacement_and_deletion()
    {
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() => model.AllRows, _folder);
        Assert.Null(store.Save("Busy"));
        var path = Path.Combine(_folder, "Busy.json");
        var original = File.ReadAllBytes(path);
        using (File.Create(path + ".lock"))
        {
            Assert.NotNull(store.SaveExisting("Busy"));
            Assert.NotNull(store.Delete("Busy"));
        }
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void A_theme_save_refuses_collisions_and_oversize_content()
    {
        var path = Path.Combine(_folder, "ocean.json");
        const string original = """{"name":"Ocean","Accent":"#33AAFF"}""";
        ThemeEditor.SaveNew(path, original);
        Assert.ThrowsAny<IOException>(() => ThemeEditor.SaveNew(path, "{}"));
        Assert.Equal(original, File.ReadAllText(path));
        var other = Path.Combine(_folder, "other.json");
        Assert.Throws<IOException>(() => ThemeEditor.SaveNew(other, new string('ä', (int)FileLimits.ThemeBytes)));
        Assert.False(File.Exists(other));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
        var registry = new ThemeRegistry(new Theme(), null, _folder, _ => { });
        registry.Tick(10_000);
        Assert.NotNull(registry.Get("Ocean"));
    }

    private sealed class PictureOnly
    {
        [Picture] public string? Background = "old.png";
    }

    [Fact]
    public void A_single_explicit_null_can_clear_a_shared_picture()
    {
        var sample = new PictureOnly { Background = null };
        var model = MenuModel.Build(sample);
        var sharing = new ConfigSharing(() => model.AllRows, ShareCode.AppId("picture"));
        var code = sharing.ToCode(false);
        sample.Background = "old.png";
        Assert.Null(sharing.Read(code, out var json));
        Assert.Equal(1, sharing.Apply(sharing.Prepare(json)));
        Assert.Null(sample.Background);
    }

    [Fact]
    public void A_closed_app_cannot_overwrite_an_unrelated_value_saved_by_its_successor()
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{"settings":{"Speed":10,"Flag":false}}""");
        using var old = LaniakeaMenu.Create(new Sample(), options);
        old.Attach(new FakeBackend());
        old.Dispose();
        Assert.True(old.Closed.IsCompletedSuccessfully);

        using (var next = LaniakeaMenu.Create(new Sample(), options))
        {
            next.Attach(new FakeBackend());
            next.Set(s => s.Speed, 30);
            next.Dispose();
        }

        old.Set(s => s.Flag, true);
        Assert.True(old.Settings.Flag); // local setters remain usable
        var latest = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!;
        Assert.Equal(30, latest["Speed"]!.GetValue<int>());
        Assert.False(latest["Flag"]!.GetValue<bool>());
    }

    [Fact]
    public void Selecting_an_existing_config_preserves_its_exact_file_identity()
    {
        File.WriteAllText(Path.Combine(_folder, "Build.2.json"), """{"settings":{"Speed":22}}""");
        File.WriteAllText(Path.Combine(_folder, "Build2.json"), """{"settings":{"Speed":33}}""");
        var settings = new Sample();
        var model = MenuModel.Build(settings);
        var store = new ConfigStore(() => model.AllRows, _folder);
        Assert.Contains(store.List(), entry => entry.Name == "Build.2");
        Assert.True(store.Exists("Build.2"));
        Assert.Null(store.Load("Build.2"));
        Assert.Equal(22, settings.Speed);
        settings.Speed = 45;
        Assert.Null(store.SaveExisting("Build.2"));
        Assert.Null(store.Load("Build.2"));
        Assert.Equal(45, settings.Speed);
        Assert.Null(store.Load("Build2"));
        Assert.Equal(33, settings.Speed);
        Assert.NotNull(store.Delete("../Build2"));

        Assert.Null(store.Delete("Build.2"));
        Assert.False(File.Exists(Path.Combine(_folder, "Build.2.json")));
        Assert.True(File.Exists(Path.Combine(_folder, "Build2.json")));
    }

    [Fact]
    public void An_unconfirmed_new_config_never_replaces_one_created_during_serialization()
    {
        var path = Path.Combine(_folder, "Raced.json");
        const string external = """{"version":1,"settings":{"Speed":77}}""";
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() =>
        {
            File.WriteAllText(path, external);
            return model.AllRows;
        }, _folder);

        Assert.False(store.Exists("Raced"));
        Assert.NotNull(store.Save("Raced"));
        Assert.Equal(external, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact]
    public void Overwriting_a_config_that_disappears_during_serialization_does_not_recreate_it()
    {
        var path = Path.Combine(_folder, "Removed.json");
        File.WriteAllText(path, """{"version":1,"settings":{"Speed":77}}""");
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() =>
        {
            File.Delete(path);
            return model.AllRows;
        }, _folder);

        Assert.True(store.Exists("Removed"));
        Assert.NotNull(store.SaveExisting("Removed"));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact]
    public void Changing_the_app_theme_does_not_wait_for_an_unrelated_locked_theme_file()
    {
        var path = Path.Combine(_folder, "ocean.json");
        File.WriteAllText(path, """{"name":"Ocean","Accent":"#33AAFF"}""");
        var registry = new ThemeRegistry(new Theme(), null, _folder, _ => { });
        var baseTheme = registry.Get("Default")!;
        var replacement = baseTheme with { CardRadius = baseTheme.CardRadius + 10 };
        var oldVersion = registry.Version;
        var ocean = registry.Get("Ocean")!;

        // Both JSON strings have the same size, and a fast rewrite can share
        // the old last-write tick. Make the edit visible to the disk watcher.
        var oldWriteTime = File.GetLastWriteTimeUtc(path);
        File.WriteAllText(path, """{"name":"Ocean","Accent":"#FF3300"}""");
        File.SetLastWriteTimeUtc(path, oldWriteTime.AddSeconds(10));
        Assert.NotEqual(oldWriteTime, File.GetLastWriteTimeUtc(path));

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            registry.Tick(10_000); // first reload fails on the exclusive lock
            Assert.Same(ocean, registry.Get("Ocean"));
            Assert.Equal(oldVersion, registry.Version);

            registry.SetApp(replacement);
            Assert.Same(replacement, registry.Get("Default"));
            Assert.True(registry.Version > oldVersion);
            Assert.Contains("Ocean", registry.Names);
            Assert.Equal(ocean.Accent, registry.Get("Ocean")!.Accent);
            Assert.Equal(replacement.CardRadius, registry.Get("Ocean")!.CardRadius);
        }
        registry.Tick(12_000); // retry, without a second file change
        Assert.True(ThemeTokens.TryHex("#FF3300", out var changedAccent));
        Assert.Equal(changedAccent, registry.Get("Ocean")!.Accent);
    }

    [Fact]
    public async Task An_old_write_blocked_before_rename_cannot_publish_after_retirement()
    {
        var path = Path.Combine(_folder, "ownership.txt");
        File.WriteAllText(path, "baseline");
        using var prepared = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        var writer = new BackgroundWriter(beforeMove: () =>
        {
            prepared.Set();
            resume.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        });

        try
        {
            Assert.False(writer.Write(path, "old pending write", TimeSpan.FromMilliseconds(50), out var oldWrite));
            Assert.True(prepared.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.True(writer.Retire());
            Assert.False(writer.Write(path, "new task from retired app", TimeSpan.FromSeconds(1)));
            BackgroundWriter.WriteFile(path, "successor");
            resume.Set();
            Assert.False(await oldWrite.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.Equal("successor", File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
        }
        finally
        {
            resume.Set();
            writer.Flush(TimeSpan.FromSeconds(5));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_explicit_saved_null_round_trips_instead_of_loading_the_default(bool registerEarly)
    {
        var options = Options();
        using (var app = LaniakeaMenu.Create(new Sample(), options))
        {
            var volume = app.Saved<int?>("volume", 42);
            app.Attach(new FakeBackend());
            volume.Value = null;
            app.Dispose();
        }

        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["values"]!.AsObject();
        Assert.True(saved.ContainsKey("volume"));
        Assert.Null(saved["volume"]);

        using var next = LaniakeaMenu.Create(new Sample(), options);
        var existing = registerEarly ? next.Saved<int?>("volume", 42) : null;
        next.Attach(new FakeBackend());
        Assert.Null((existing ?? next.Saved<int?>("volume", 42)).Value);
    }

    [Theory]
    [InlineData("""{"version":1,"version":1,"settings":{"Flag":true}}""")]
    [InlineData("""{"version":1,"settings":{"Flag":true,"Flag":false}}""")]
    public void Duplicate_json_members_are_refused_and_a_settings_file_is_backed_up(string json)
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, json);
        using var app = LaniakeaMenu.Create(new Sample(), options);
        app.Attach(new FakeBackend());
        Assert.True(app.IsRunning);
        Assert.False(app.Settings.Flag);
        Assert.NotNull(app.SettingsStore.BrokenCopy);
        Assert.Equal(json, File.ReadAllText(app.SettingsStore.BrokenCopy));

        var imported = app.Config.FromCode(json);
        Assert.False(imported.Applied);
        Assert.NotNull(imported.Problem);
    }

    [Fact]
    public void A_temporary_theme_read_failure_is_retried_without_another_filesystem_change()
    {
        var registry = new ThemeRegistry(new Theme(), null, _folder, _ => { });
        var path = Path.Combine(_folder, "ocean.json");
        File.WriteAllText(path, """{"name":"Ocean","Accent":"#33AAFF"}""");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            registry.Tick(10_000);
            Assert.Null(registry.Get("Ocean"));
        }

        registry.Tick(12_000);
        var original = Assert.IsType<Theme>(registry.Get("Ocean"));
        File.WriteAllText(path, """{"name":"Ocean","Accent":"#FF3300"}""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            registry.Tick(14_000);
            Assert.Same(original, registry.Get("Ocean"));
        }
        registry.Tick(16_000);
        Assert.NotEqual(original.Accent, Assert.IsType<Theme>(registry.Get("Ocean")).Accent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_theme_folder_is_kept_on_unavailable_io_and_removed_only_when_missing(bool denied)
    {
        var folder = Path.Combine(_folder, "themes");
        var parked = Path.Combine(_folder, "parked");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "ocean.json"), """{"name":"Ocean","Accent":"#33AAFF"}""");
        var unavailable = false;
        FileInfo[] ListFiles(string path)
        {
            if (unavailable)
                throw denied ? new UnauthorizedAccessException("test: access denied") : new IOException("test: unavailable");
            return new DirectoryInfo(path).GetFiles("*.json");
        }

        var registry = new ThemeRegistry(new Theme(), null, folder, _ => { }, ListFiles);
        var original = Assert.IsType<Theme>(registry.Get("Ocean"));
        var version = registry.Version;

        // Directory.Exists returns false for inaccessible paths. Simulate the
        // same two observations without changing the machine's permissions.
        Directory.Move(folder, parked);
        unavailable = true;
        Assert.False(Directory.Exists(folder));
        registry.Tick(10_000);
        registry.Tick(12_000);
        Assert.Same(original, registry.Get("Ocean"));
        Assert.Equal(version, registry.Version);

        File.WriteAllText(Path.Combine(parked, "ocean.json"), """{"name":"Ocean","Accent":"#FF3300"}""");
        Directory.Move(parked, folder);
        unavailable = false;
        registry.Tick(14_000);
        Assert.NotEqual(original.Accent, Assert.IsType<Theme>(registry.Get("Ocean")).Accent);

        Directory.Move(folder, parked);
        registry.Tick(16_000); // here GetFiles reports actual absence
        Assert.Null(registry.Get("Ocean"));
        Assert.DoesNotContain("Ocean", registry.Names);
    }

    [Fact]
    public void An_add_and_remove_publish_the_same_lookup_and_draw_order()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var panels = app.Panels;
        // Hold the order gate to hook the old gap between publishing lookup and order.
        var gate = typeof(PanelList).GetField("_panels", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panels)!;
        var adding = new Thread(() => panels.Add("Probe", _ => { })) { IsBackground = true };
        lock (gate)
        {
            adding.Start();
            Assert.True(SpinWait.SpinUntil(
                () => (adding.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(5)));
            panels.Remove("Probe");
        }

        Assert.True(adding.Join(TimeSpan.FromSeconds(5)));
        Assert.Equal(panels["Probe"] is not null, panels.Names.Contains("Probe"));
    }

    [Fact]
    public async Task Run_refuses_to_wait_on_the_active_attach_thread()
    {
        // Keep the worker background and release the old blocked app on failure.
        var started = new TaskCompletionSource<LaniakeaApp<Sample>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = new Thread(() =>
        {
            try
            {
                using var app = LaniakeaMenu.Create(new Sample(), Options());
                app.Attach(new FakeBackend());
                started.SetResult(app);
                result.SetResult(Record.Exception(app.Run));
            }
            catch (Exception error)
            {
                started.TrySetException(error);
                result.TrySetException(error);
            }
        }) { IsBackground = true };
        owner.Start();
        var active = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        try
        {
            var error = await result.Task.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
            Assert.IsType<InvalidOperationException>(error);
        }
        finally
        {
            if (!result.Task.IsCompleted)
            {
                active.Setup.Context.ReleaseCurrent();
                active.Lifecycle.Close(); // releases the demonstration of the old self-wait
            }
            owner.Join(TimeSpan.FromSeconds(5));
        }
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{\"settings\":{},\"settings\":{}}")]
    [InlineData("{}")]
    [InlineData("{\"settings\":[]}")]
    public void Invalid_config_structure_survives_overwrite(string original)
    {
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() => model.AllRows, _folder);
        var path = Path.Combine(_folder, "Ocean.json");
        File.WriteAllText(path, original);
        Assert.NotNull(store.SaveExisting("Ocean"));
        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public void Confirmation_expires_when_the_same_filename_gets_new_contents()
    {
        var model = MenuModel.Build(new Sample());
        var store = new ConfigStore(() => model.AllRows, _folder);
        var control = new ConfigsControl();
        Assert.Null(store.Save("Ocean"));
        var revision = store.Revision("Ocean");
        Assert.False(control.ConfirmOverwrite("Ocean", 1, revision));
        var path = Path.Combine(_folder, "Ocean.json");
        const string changed = """{"settings":{"Speed":17}}""";
        File.WriteAllText(path, changed);
        var next = store.Revision("Ocean");
        Assert.False(control.ConfirmOverwrite("Ocean", 2, next));
        Assert.NotNull(store.SaveExisting("Ocean", revision));
        Assert.Equal(changed, File.ReadAllText(path));
        Assert.True(control.ConfirmOverwrite("Ocean", 3, next));
        Assert.Null(store.SaveExisting("Ocean", next));
    }

    [Fact]
    public void A_theme_is_only_confirmed_after_the_registry_can_read_it()
    {
        var themes = new ThemeRegistry(new Theme(), null, _folder, _ => { });
        var path = Path.Combine(_folder, "Ocean.json");
        ThemeEditor.SaveNew(path, """{"name":"Ocean","Accent":"#33AAFF"}""");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(ThemeEditor.ReloadSaved(themes, "Ocean"));
        Assert.True(ThemeEditor.ReloadSaved(themes, "Ocean"));
    }

    [Fact]
    public void Closing_before_draw_reports_the_newer_file_and_keeps_it_intact()
    {
        var options = Options();
        const string original = """{"version":99,"settings":{}}""";
        File.WriteAllText(options.SettingsFile!, original);
        using var app = LaniakeaMenu.Create(new Sample(), options);
        app.Attach(new FakeBackend());
        app.Dispose();
        Assert.Contains(app.Log.Entries, entry => entry.Text.Contains("version 99"));
        Assert.Null(app.Error);
        Assert.Equal(original, File.ReadAllText(options.SettingsFile!));
    }
}
