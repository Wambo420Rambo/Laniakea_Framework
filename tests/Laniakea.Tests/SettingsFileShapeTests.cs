using System.Text.Json.Nodes;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

// A settings file whose version or sections aren't what this app writes, and nested
// settings objects that code set to null.
public sealed class SettingsFileShapeTests : IDisposable
{
    public sealed class Aim
    {
        [Toggle] public bool Enabled;
        [Slider(0, 180)] public float Fov = 90;
    }

    public sealed class Settings
    {
        [Toggle] public bool On;
        [Section("Aim")] public Aim? Aim = new();
    }

    public sealed class Uncopyable
    {
        public static volatile bool Fail;
        [Toggle] public bool On;
        public Uncopyable() { if (Fail) throw new InvalidOperationException("no copies"); }
    }

    // No first copy (the settings can't be copied) and a Set before the start that waits for a
    // thread calling Snapshot(): Snapshot() gives up with an error instead of deadlocking.
    [Fact]
    public void Snapshot_without_a_copy_does_not_wait_forever_for_a_Set_before_the_start()
    {
        var settings = new Uncopyable();
        Uncopyable.Fail = true;
        try
        {
            var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = "nocopy-" + Guid.NewGuid().ToString("N"), AutoSave = false });
            try
            {
                Exception? error = null;
                app.Set(_ =>
                {
                    var worker = Task.Run(() => { try { app.Snapshot(); } catch (Exception e) { error = e; } });
                    Assert.True(worker.Wait(TimeSpan.FromSeconds(10)), "Snapshot() waited for the Set.");
                });
                Assert.IsType<InvalidOperationException>(error);
                Assert.Contains("Snapshot() has no copy", error!.Message);
            }
            finally
            {
                app.Dispose();
            }
        }
        finally
        {
            Uncopyable.Fail = false;
        }
    }

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"laniakea-shape-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        var folder = Path.GetDirectoryName(_path)!;
        foreach (var file in Directory.EnumerateFiles(folder, Path.GetFileNameWithoutExtension(_path) + "*"))
            File.Delete(file);
    }

    private SettingsFile FileFor(Settings settings, int version = 1) =>
        new(MenuModel.Build(settings), _path, () => new Settings()) { Version = version, Migrate = (document, _) => document };

    [Theory]
    [InlineData("\"99\"")]
    [InlineData("99.5")]
    [InlineData("2147483648")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("true")]
    [InlineData("[1]")]
    public void A_version_that_is_not_a_whole_number_from_1_is_never_overwritten(string version)
    {
        var text = "{\"version\":" + version + ",\"settings\":{\"On\":true}}";
        File.WriteAllText(_path, text);
        var file = FileFor(new Settings(), version: 2);

        Assert.Equal(0, file.Load());
        Assert.NotNull(file.LoadProblem);
        file.MarkChanged(0);
        file.Flush();
        Assert.Null(file.Retire());
        Assert.Equal(text, File.ReadAllText(_path));
    }

    [Theory]
    [InlineData("2.0", true)]
    [InlineData("null", true)]
    [InlineData("1", true)]
    [InlineData("3", false)]
    public void A_whole_number_version_or_none_still_reads(string version, bool reads)
    {
        File.WriteAllText(_path, "{\"version\":" + version + ",\"settings\":{\"On\":true}}");
        var settings = new Settings();
        var file = FileFor(settings, version: 2);
        file.Load();
        Assert.Equal(reads, settings.On);
        Assert.Equal(reads, file.LoadProblem is null);
    }

    [Theory]
    [InlineData("settings", "[]")]
    [InlineData("menu", "1")]
    [InlineData("values", "\"x\"")]
    [InlineData("window", "[1,2]")]
    public void A_section_of_the_wrong_type_is_kept_aside_like_a_broken_file(string section, string value)
    {
        var text = "{\"version\":1,\"" + section + "\":" + value + "}";
        File.WriteAllText(_path, text);
        var file = FileFor(new Settings());

        Assert.Equal(0, file.Load());
        Assert.Contains(section, file.LoadProblem);
        Assert.NotNull(file.BrokenCopy);
        Assert.Equal(text, File.ReadAllText(file.BrokenCopy!));
    }

    [Fact]
    public void Rows_of_a_nested_object_set_to_null_are_skipped_by_saving_and_Set()
    {
        var settings = new Settings();
        var model = MenuModel.Build(settings); // nested rows read their object through its owner each time
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = "shape-" + Guid.NewGuid().ToString("N"), AutoSave = false });
        try
        {
            app.Set(s => s.Aim = null);
            app.Set(s => s.On = true); // checks every row, the Aim rows included
            Assert.True(app.Settings.On);
            Assert.Null(app.Settings.Aim);

            var saved = SettingsJson.Write(model.AllRows);
            Assert.True(saved["On"]!.GetValue<bool>());
            Assert.False(saved.ContainsKey("Aim"));

            app.Set(s => s.Aim = new Aim { Fov = 10 });
            Assert.Equal(10, app.Settings.Aim!.Fov);
        }
        finally
        {
            app.Dispose();
        }
    }
}
