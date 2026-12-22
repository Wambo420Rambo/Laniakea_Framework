using System.Numerics;
using System.Text.Json.Nodes;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class SettingsFileTests : IDisposable
{
    public enum Mode { Closest, Crosshair }

    private sealed class Sample
    {
        [Page("Aimbot")]
        [Section("Targeting")]
        [Toggle] public bool Enabled = true;
        [Keybind] public Bind AimKey = new(Key.Mouse5);
        [Slider(0, 180)] public float Fov = 42;
        [Dropdown] public Mode TargetMode;
        [Color] public Vector4 Tint = new(1, 0, 0, 1);
        [ZonePicker] public Zone AimZone = Zone.Head;
    }

    private sealed class OutOfRange
    {
        [Slider(0, 10)] public float Value = 99f;
        [Toggle(Hotkey = Key.F1)] public bool On;
    }

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"laniakea-test-{Guid.NewGuid():N}.json");

    private string BadPath => Path.ChangeExtension(_path, ".bad.json");

    public void Dispose()
    {
        foreach (var path in new[] { _path, BadPath, _path + ".tmp" })
            if (File.Exists(path)) File.Delete(path);
        if (Directory.Exists(_path)) Directory.Delete(_path);
    }

    private SettingsFile FileFor(Sample settings) =>
        new(MenuModel.Build(settings), _path, () => new Sample());

    [Fact]
    public void A_null_migration_preserves_the_original_as_a_broken_copy()
    {
        const string original = """{"version":1,"settings":{"Fov":87}}""";
        File.WriteAllText(_path, original);
        var file = new SettingsFile(MenuModel.Build(new Sample()), _path, null)
        {
            Version = 2,
            Migrate = (_, _) => null!,
        };
        Assert.Equal(0, file.Load());
        Assert.Contains("OnMigrate", file.LoadProblem);
        Assert.Equal(BadPath, file.BrokenCopy);
        Assert.True(file.Save());
        Assert.Equal(original, File.ReadAllText(BadPath));
    }

    [Theory]
    [InlineData("2", 2)]
    [InlineData("2.0", 2)]
    [InlineData("0.02e2", 2)]
    [InlineData("21474836470e-1", int.MaxValue)]
    [InlineData("1.0000000000000001", 0)]
    [InlineData("2.00000000000000000000000000000000000000001", 0)]
    [InlineData("1e-1000", 0)]
    [InlineData("0", 0)]
    [InlineData("2147483648", 0)]
    [InlineData("\"2\"", 0)]
    public void Schema_numbers_must_be_exact_positive_integers(string token, int expected)
    {
        var document = JsonNode.Parse("{\"version\":" + token + "}")!.AsObject();
        Assert.Equal(expected > 0, Migration.TryReadVersion(document, out var version));
        if (expected > 0) Assert.Equal(expected, version);
    }

    [Fact]
    public void Retries_with_changing_error_text_report_once_until_a_successful_write()
    {
        var attempts = 0;
        var writer = new BackgroundWriter(beforeMove: () =>
        {
            var n = Interlocked.Increment(ref attempts);
            if (n != 6) throw new UnauthorizedAccessException($"temp-{n}.json");
        });
        var file = new SettingsFile(MenuModel.Build(new Sample()), _path, null, writer: writer);
        var reports = new List<string>();
        for (var n = 0; n < 5; n++)
        {
            Assert.False(file.Save());
            file.ReportProblems((message, isLoad) => { Assert.False(isLoad); reports.Add(message); });
        }
        Assert.Contains("temp-1.json", Assert.Single(reports));

        Assert.True(file.Save());
        Assert.False(file.Save()); // no frame had to observe the successful write
        file.ReportProblems((message, isLoad) => { Assert.False(isLoad); reports.Add(message); });
        Assert.Equal(2, reports.Count);
        Assert.Contains("temp-7.json", reports[1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Close_resolves_a_pending_write_at_retirement(bool finishBeforeRetire)
    {
        File.WriteAllText(_path, "before");
        using var prepared = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        var writer = new BackgroundWriter(beforeMove: () =>
        {
            prepared.Set();
            if (!resume.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
        });
        var file = new SettingsFile(MenuModel.Build(new Sample()), _path, () => new Sample(), writer: writer);
        try
        {
            Assert.False(file.Save(TimeSpan.Zero));
            Assert.True(prepared.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            file.Flush(TimeSpan.Zero);
            Assert.Null(file.Problem);
            if (finishBeforeRetire)
            {
                resume.Set();
                Assert.True(file.WaitForWrites());
                Assert.Null(file.Retire());
                Assert.NotNull(JsonNode.Parse(File.ReadAllText(_path)));
            }
            else
            {
                Assert.Contains("Pending changes were not written", file.Retire());
                File.WriteAllText(_path, "successor");
                resume.Set();
                Assert.True(file.WaitForWrites());
                Assert.Equal("successor", File.ReadAllText(_path));
            }
        }
        finally
        {
            resume.Set();
            writer.Flush(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void Closing_does_not_duplicate_a_pending_recovery_write()
    {
        File.WriteAllText(_path, "before");
        var attempts = 0;
        using var recoveryPrepared = new ManualResetEventSlim();
        using var publishRecovery = new ManualResetEventSlim();
        using var duplicatePrepared = new ManualResetEventSlim();
        using var releaseDuplicate = new ManualResetEventSlim();
        var writer = new BackgroundWriter(beforeMove: () =>
        {
            switch (Interlocked.Increment(ref attempts))
            {
                case 1: throw new UnauthorizedAccessException("first write blocked");
                case 2:
                    recoveryPrepared.Set();
                    if (!publishRecovery.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
                    break;
                default:
                    duplicatePrepared.Set();
                    if (!releaseDuplicate.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
                    break;
            }
        });
        var file = new SettingsFile(MenuModel.Build(new Sample { Fov = 77 }), _path, null, writer: writer);
        try
        {
            Assert.False(file.Save());
            Assert.False(file.Save(TimeSpan.Zero));
            Assert.True(recoveryPrepared.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

            file.Flush(TimeSpan.Zero); // recovery is pending; there are no newer changes
            publishRecovery.Set();
            Assert.True(SpinWait.SpinUntil(() => duplicatePrepared.IsSet || !writer.Busy, TimeSpan.FromSeconds(5)));
            Assert.Equal(77f, JsonNode.Parse(File.ReadAllText(_path))!["settings"]!["Fov"]!.GetValue<float>());
            Assert.Null(file.Retire());
            Assert.False(duplicatePrepared.IsSet);
        }
        finally
        {
            publishRecovery.Set();
            releaseDuplicate.Set();
            writer.Flush(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void Closing_reports_a_failed_write_but_not_one_fixed_by_a_later_save()
    {
        var attempts = 0;
        var writer = new BackgroundWriter(beforeMove: () =>
        {
            if (Interlocked.Increment(ref attempts) <= 2) throw new IOException("test write blocked");
        });
        var settings = new Sample { Fov = 77 };
        var file = new SettingsFile(MenuModel.Build(settings), _path, () => new Sample(), writer: writer);
        File.WriteAllText(_path, "before");
        Assert.False(file.Save());
        file.Flush();
        Assert.Contains("test write blocked", file.Problem);
        Assert.Equal("before", File.ReadAllText(_path));
        Assert.True(file.Save());
        Assert.Null(file.Retire());
        Assert.Equal(77f, JsonNode.Parse(File.ReadAllText(_path))!["settings"]!["Fov"]!.GetValue<float>());
    }

    [Fact]
    public void Closing_reports_an_unresolved_write_and_does_not_replace_the_original()
    {
        File.WriteAllText(_path, "before");
        var writer = new BackgroundWriter(beforeMove: () => throw new IOException("test write blocked"));
        var file = new SettingsFile(MenuModel.Build(new Sample()), _path, () => new Sample(), writer: writer);
        file.MarkChanged(0);
        file.Flush();
        Assert.Contains("test write blocked", file.Retire());
        Assert.Equal("before", File.ReadAllText(_path));
    }

    [Fact]
    public void Closing_a_newer_file_reports_only_a_load_problem_and_preserves_it()
    {
        const string newer = """{"version":99}""";
        File.WriteAllText(_path, newer);
        var file = FileFor(new Sample());
        Assert.Equal(0, file.Load());
        Assert.NotNull(file.LoadProblem);
        Assert.Null(file.Problem);
        file.MarkChanged(0);
        file.Flush();
        Assert.Null(file.Retire());
        Assert.Equal(newer, File.ReadAllText(_path));
    }

    [Fact]
    public void Tab_resolution_prefers_exact_case_and_rejects_an_ambiguous_match()
    {
        var sections = new[] { "Audio", "audio", "Video" }
            .Select(name => new Section(name, Icon.None, 0, []) { Tab = name }).ToArray();
        var page = new Page("Main", null, Icon.None, sections);

        Assert.Equal("Audio", LaniakeaApp<Sample>.ResolveTab(page, "Audio"));
        Assert.Equal("audio", LaniakeaApp<Sample>.ResolveTab(page, "audio"));
        Assert.Equal("Video", LaniakeaApp<Sample>.ResolveTab(page, "VIDEO"));
        var ambiguous = Assert.Throws<ArgumentException>(() => LaniakeaApp<Sample>.ResolveTab(page, "AuDiO"));
        Assert.Contains("\"Audio\"", ambiguous.Message);
        Assert.Contains("\"audio\"", ambiguous.Message);
        Assert.Throws<ArgumentException>(() => LaniakeaApp<Sample>.ResolveTab(page, "Missing"));
    }

    [Fact]
    public void A_failed_snapshot_keeps_the_old_file_and_is_retried_on_close()
    {
        var file = FileFor(new Sample());
        var value = file.Values.Get("sample", 0f);
        Assert.True(file.Save());
        var prior = File.ReadAllText(_path);

        value.Value = float.NaN;
        Assert.False(file.Save());
        Assert.Contains("Couldn't save", file.Problem);
        Assert.Equal(prior, File.ReadAllText(_path));

        file.MarkChanged(0);
        file.Tick(SettingsFile.DebounceMilliseconds);
        Assert.Contains("Couldn't save", file.Problem);
        Assert.Equal(prior, File.ReadAllText(_path));

        var messages = new List<(string Text, bool IsLoad)>();
        file.ReportProblems((message, isLoad) => messages.Add((message, isLoad)));
        file.ReportProblems((message, isLoad) => messages.Add((message, isLoad)));
        Assert.False(Assert.Single(messages).IsLoad);

        value.Value = 12f;
        // Don't let the normal saved-value dirty flag make this test pass.
        Assert.True(file.Values.TakeChanged());
        file.Flush();
        Assert.Null(file.Problem);
        Assert.Equal(12f, JsonNode.Parse(File.ReadAllText(_path))!["values"]!["sample"]!.GetValue<float>());
    }

    [Fact]
    public void Technical_diagnostics_omit_the_local_path_and_raw_error()
    {
        var file = FileFor(new Sample());
        File.WriteAllText(_path, "{");
        file.Load();
        Assert.NotNull(file.LoadProblem);

        var text = Laniakea.Builtin.LogPage.TechnicalDiagnostics(file, null);
        Assert.Contains("Settings storage: Old file broken", text);
        Assert.Contains("Game connection: No bridge open", text);
        Assert.DoesNotContain(_path, text);
        Assert.DoesNotContain(file.LoadProblem, text);
    }

    [Fact]
    public void A_load_failure_is_reported_once_and_the_original_is_kept()
    {
        const string broken = "{";
        File.WriteAllText(_path, broken);
        var file = FileFor(new Sample());

        Assert.Equal(0, file.Load());
        var messages = new List<(string Text, bool IsLoad)>();
        file.ReportProblems((message, isLoad) => messages.Add((message, isLoad)));
        file.ReportProblems((message, isLoad) => messages.Add((message, isLoad)));

        var problem = Assert.Single(messages);
        Assert.True(problem.IsLoad);
        Assert.Contains("Couldn't read", problem.Text);
        Assert.Equal(broken, File.ReadAllText(BadPath));
    }

    [Fact]
    public void The_window_size_and_position_are_saved_and_bad_ones_are_ignored()
    {
        var file = FileFor(new Sample());
        file.WindowSize = new Vector2(901.4f, 640f);
        file.WindowPosition = new Vector2(120.6f, 84.2f);
        file.Save();

        var again = FileFor(new Sample());
        again.Load();
        Assert.Equal(new Vector2(901, 640), again.WindowSize);
        Assert.Equal(new Vector2(121, 84), again.WindowPosition);

        File.WriteAllText(_path, "{\"version\":1,\"window\":{\"width\":\"wide\",\"height\":-3,\"x\":\"left\",\"y\":2}}");
        var broken = FileFor(new Sample());
        broken.Load();
        Assert.Null(broken.WindowSize);
        Assert.Null(broken.WindowPosition);
        Assert.Null(broken.LoadProblem);

        File.WriteAllText(_path, "{\"version\":1,\"window\":{\"x\":12.5,\"y\":-40}}");
        var positionOnly = FileFor(new Sample());
        positionOnly.Load();
        Assert.Null(positionOnly.WindowSize);
        Assert.Equal(new Vector2(12.5f, -40), positionOnly.WindowPosition);
    }

    [Fact]
    public void Wrong_json_root_is_preserved_before_the_next_save()
    {
        const string original = "[1,2,3]\n";
        File.WriteAllText(_path, original);
        var file = FileFor(new Sample());

        Assert.Equal(0, file.Load());
        Assert.NotNull(file.LoadProblem);
        Assert.Equal(BadPath, file.BrokenCopy);
        Assert.Equal(original, File.ReadAllText(BadPath));
        Assert.True(file.Save());
        Assert.Equal(original, File.ReadAllText(BadPath));
    }

    [Fact]
    public void Saved_settings_load_back_into_a_new_object()
    {
        var before = new Sample { Enabled = false, AimKey = new Bind(Key.F), Fov = 90, TargetMode = Mode.Crosshair, Tint = new(0, 0.5f, 1, 0.25f) };
        before.AimZone = Zone.Neck;
        FileFor(before).Save();

        var after = new Sample();
        var loaded = FileFor(after).Load();

        Assert.Equal(6, loaded);
        Assert.False(after.Enabled);
        Assert.Equal(Key.F, after.AimKey.Key);
        Assert.Equal(90, after.Fov);
        Assert.Equal(Mode.Crosshair, after.TargetMode);
        Assert.Equal(new Vector4(0, 0.5f, 1, 0.25f), after.Tint);
        Assert.Equal(Zone.Neck, after.AimZone);
    }

    [Fact]
    public void Missing_file_keeps_the_defaults()
    {
        var settings = new Sample();
        Assert.Equal(0, FileFor(settings).Load());
        Assert.Equal(42, settings.Fov);
    }

    [Fact]
    public void Bad_entries_are_skipped_and_the_rest_load()
    {
        File.WriteAllText(_path, """{ "version": 1, "settings": { "Fov": "lots", "Enabled": false, "Unknown": 1 } }""");
        var settings = new Sample();

        Assert.Equal(1, FileFor(settings).Load());
        Assert.False(settings.Enabled);
        Assert.Equal(42, settings.Fov);
    }

    [Fact]
    public void Broken_file_is_kept_aside_and_reported()
    {
        File.WriteAllText(_path, "{ not json");
        var file = FileFor(new Sample());

        Assert.Equal(0, file.Load());
        Assert.NotNull(file.LoadProblem);
        Assert.Equal(BadPath, file.BrokenCopy);
        Assert.Equal("{ not json", File.ReadAllText(BadPath));

        // The next save writes a fresh file and leaves the broken copy alone.
        Assert.True(file.Save());
        Assert.Equal("{ not json", File.ReadAllText(BadPath));
        Assert.NotNull(file.LoadProblem);
    }

    [Fact]
    public void Failed_save_is_tried_again()
    {
        Directory.CreateDirectory(_path); // a folder where the file should be: every write fails
        var file = FileFor(new Sample());
        file.MarkChanged(now: 0);

        file.Tick(SettingsFile.DebounceMilliseconds);
        file.WaitForWrites();
        Assert.NotNull(file.Problem);

        Directory.Delete(_path);
        file.Tick(SettingsFile.DebounceMilliseconds + SettingsFile.RetryMilliseconds - 1);
        file.WaitForWrites();
        Assert.False(File.Exists(_path));

        file.Tick(SettingsFile.DebounceMilliseconds + SettingsFile.RetryMilliseconds);
        file.WaitForWrites();
        Assert.True(File.Exists(_path));
        Assert.Null(file.Problem);
    }

    [Fact]
    public void A_slow_disk_never_holds_up_a_frame_and_only_the_newest_settings_are_written()
    {
        using var gate = new ManualResetEventSlim();
        var written = new List<string>();
        var writer = new BackgroundWriter((_, text) => { gate.Wait(); lock (written) written.Add(text); });
        var settings = new Sample();
        var file = new SettingsFile(MenuModel.Build(settings), _path, () => new Sample(), writer: writer);

        file.MarkChanged(0);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        file.Tick(SettingsFile.DebounceMilliseconds); // the write blocks on the gate, the frame doesn't
        settings.Fov = 7;
        file.MarkChanged(1000);
        file.Tick(1000 + SettingsFile.DebounceMilliseconds);
        settings.Fov = 9;
        file.MarkChanged(2000);
        file.Tick(2000 + SettingsFile.DebounceMilliseconds);
        Assert.True(clock.ElapsedMilliseconds < 200);

        gate.Set();
        file.WaitForWrites();
        Assert.Contains("\"Fov\": 9", written[^1]);
        Assert.True(written.Count <= 2); // the middle save was replaced by the newest before it was written
    }

    [Fact]
    public void A_blocked_background_write_times_out_without_reporting_a_failure_and_still_writes_the_newest_text()
    {
        using var gate = new ManualResetEventSlim();
        var writer = new BackgroundWriter((path, text) =>
        {
            gate.Wait();
            BackgroundWriter.WriteFile(path, text);
        });
        var settings = new Sample();
        var file = new SettingsFile(MenuModel.Build(settings), _path, () => new Sample(), writer: writer);

        file.MarkChanged(0);
        file.Tick(SettingsFile.DebounceMilliseconds); // starts the blocked write
        settings.Fov = 9;
        file.MarkChanged(1000);
        file.Tick(1000 + SettingsFile.DebounceMilliseconds); // waits behind it

        try
        {
            Assert.False(file.Save(TimeSpan.Zero)); // never races the older write
            Assert.Null(file.Problem); // a wait timeout is not a write failure
        }
        finally
        {
            gate.Set();
        }
        Assert.True(file.WaitForWrites());
        Assert.Equal(9, JsonNode.Parse(File.ReadAllText(_path))!["settings"]!["Fov"]!.GetValue<float>());
        Assert.False(File.Exists(_path + ".tmp")); // no shared temp file
    }

    [Fact]
    public void Closing_waits_for_the_background_write_then_saves_what_is_left()
    {
        var settings = new Sample();
        var file = FileFor(settings);
        file.MarkChanged(0);
        file.Tick(SettingsFile.DebounceMilliseconds);
        settings.Fov = 77;
        file.MarkChanged(SettingsFile.DebounceMilliseconds + 1);

        file.Flush();

        Assert.Equal(77, JsonNode.Parse(File.ReadAllText(_path))!["settings"]!["Fov"]!.GetValue<float>());
    }

    [Fact]
    public void Changes_are_saved_after_the_debounce()
    {
        var file = FileFor(new Sample());
        file.MarkChanged(now: 1000);

        file.Tick(1000 + SettingsFile.DebounceMilliseconds - 1);
        Assert.False(File.Exists(_path));

        file.Tick(1000 + SettingsFile.DebounceMilliseconds);
        file.WaitForWrites();
        Assert.True(File.Exists(_path));
        Assert.Equal(1, JsonNode.Parse(File.ReadAllText(_path))!["version"]!.GetValue<int>());
    }

    [Fact]
    public void Reset_puts_back_the_class_defaults()
    {
        var settings = new Sample { Enabled = false, Fov = 1 };
        settings.AimZone = Zone.Legs;
        var file = FileFor(settings);

        file.Reset(now: 0);

        Assert.True(settings.Enabled);
        Assert.Equal(42, settings.Fov);
        Assert.Equal(Zone.Head, settings.AimZone);
    }

    [Fact]
    public void Reset_clamps_an_out_of_range_default_and_reports_each_change_once()
    {
        var settings = new OutOfRange { Value = 5f };
        var model = MenuModel.Build(settings);
        var row = model.AllRows.Single(row => row.Member!.Name == nameof(OutOfRange.On));
        row.Hotkey!.Key = Key.G; // a custom key already seen by the tracker, as after a real rebind
        var changes = new ChangeTracker(model.AllRows, () => new OutOfRange());
        var file = new SettingsFile(model, _path, () => new OutOfRange(), changes);
        var events = new List<SettingChange>();
        changes.Changed += events.Add;

        file.Reset(now: 0);
        Assert.Equal(Key.F1, row.Hotkey.Key);

        Assert.Equal(10f, settings.Value); // the class default is 99; the slider's range clamps it
        Assert.Equal(Key.F1, row.Hotkey.Key);
        Assert.Single(events, change => change.Name == "Value");
        Assert.Single(events, change => change.Name == "On.hotkey");
        Assert.All(events, change => Assert.Equal(ChangeReason.Reset, change.Reason));
        Assert.Equal(2, changes.Version);
    }

    [Fact]
    public void Without_a_path_nothing_is_written()
    {
        var file = new SettingsFile(MenuModel.Build(new Sample()), null, null);
        file.MarkChanged(0);
        file.Flush();

        Assert.False(file.AutoSave);
        Assert.False(file.CanReset);
    }

    [Fact]
    public void Broken_copies_get_a_free_name()
    {
        var folder = Path.Combine(Path.GetTempPath(), "laniakea-broken-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "my-settings.json");
            var now = new DateTime(2026, 12, 7, 23, 15, 0);
            Assert.EndsWith("my-settings.bad.json", SettingsFile.BrokenCopyName(path, now));
            File.WriteAllText(Path.Combine(folder, "my-settings.bad.json"), "");
            Assert.EndsWith("my-settings.bad-20261207-231500.json", SettingsFile.BrokenCopyName(path, now));
            File.WriteAllText(Path.Combine(folder, "my-settings.bad-20261207-231500.json"), "");
            Assert.EndsWith("my-settings.bad-20261207-231500-2.json", SettingsFile.BrokenCopyName(path, now));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
