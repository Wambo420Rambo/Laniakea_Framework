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
    public void A_blocked_background_write_makes_Save_fail_deterministically_and_still_write_the_newest_text()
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

        Assert.False(file.Save()); // never races the older write
        Assert.NotNull(file.Problem);

        gate.Set();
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
