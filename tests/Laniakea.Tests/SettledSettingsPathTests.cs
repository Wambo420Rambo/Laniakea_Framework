using System.Text.Json.Nodes;
using Laniakea.Builtin;
using Laniakea.Persistence;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class SettledSettingsPathTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "laniakea-path-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void First_start_loads_and_saves_the_real_settled_path_and_keeps_it_on_retry()
    {
        var portable = Path.Combine(_root, "portable");
        var fallback = Path.Combine(_root, "fallback");
        Directory.CreateDirectory(portable);
        Directory.CreateDirectory(fallback);
        var original = Path.Combine(portable, "settings.json");
        var selected = Path.Combine(fallback, "settings.json");
        const string provisionalJson = """{"version":1,"settings":{"On":false},"values":{"count":3}}""";
        File.WriteAllText(original, provisionalJson);
        File.WriteAllText(selected, """{"version":1,"settings":{"On":true},"values":{"count":8}}""");
        var options = new LaniakeaOptions
        {
            AutoSave = true, SingleInstance = false, ConfigsPage = false,
            ThemesFolder = null, DataDirectory = portable, SettingsFile = "settings.json",
        };
        var settings = new Sample();
        var settlements = 0;
        using var app = new LaniakeaApp<Sample>(settings, options, MenuSetup.Build(settings, options), () =>
        {
            settlements++;
            return DataFolder.Resolve("settings.json", portable, fallback, _ => false);
        });
        var count = app.Saved("count", 0);
        Assert.Equal(original, app.SettingsStore.Path);

        Assert.Throws<InvalidOperationException>(() => app.Attach(new Backend(fail: true)));
        Assert.True(settings.On);
        Assert.Equal(8, count.Value);
        Assert.Equal(selected, app.SettingsStore.Path);

        count.Value = 12;
        Assert.True(app.Attach(new Backend()).IsRunning);
        Assert.Equal(1, settlements);
        Assert.Equal(12, count.Value);
        Assert.Equal(selected, app.SettingsStore.Path);
        Assert.True(app.SettingsStore.Save());
        Assert.Equal(12, JsonNode.Parse(File.ReadAllText(selected))!["values"]!["count"]!.GetValue<int>());
        Assert.Equal(provisionalJson, File.ReadAllText(original));
    }

    [Fact]
    public void Settling_never_retargets_explicit_rooted_settings()
    {
        Directory.CreateDirectory(_root);
        var explicitPath = Path.Combine(_root, "explicit.json");
        var data = Path.Combine(_root, "data");
        File.WriteAllText(explicitPath, """{"version":1,"settings":{"On":true}}""");
        var options = new LaniakeaOptions
        {
            AutoSave = true, SingleInstance = false, ConfigsPage = false,
            ThemesFolder = null, DataDirectory = data, SettingsFile = explicitPath,
        };
        Assert.Equal(explicitPath, options.SettleFiles());
        Assert.False(File.Exists(Path.Combine(data, "explicit.json")));
    }

    [Fact]
    public void Settling_reports_and_uses_one_storage_decision()
    {
        var portable = Path.Combine(_root, "portable");
        var fallback = Path.Combine(_root, "fallback");
        var writable = true;
        var probes = 0;
        var choices = new List<bool>();
        var path = DataFolder.Resolve("settings.json", portable, fallback, _ => { probes++; return writable; },
            shipped: false, DataFolder.MarkerName, ShippedFiles.ManifestName, onSelected: perUser =>
            {
                choices.Add(perUser);
                writable = false; // a second probe would choose a different location
            });
        Assert.Equal(Path.Combine(portable, "settings.json"), path);
        Assert.Equal(1, probes);
        Assert.Equal([false], choices);
    }

    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private sealed class Backend(bool fail = false) : ILaniakeaBackend
    {
        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => IntPtr.Zero;
        public void DestroyTexture(IntPtr texture) { }
        public bool RebuildFonts(Action addFonts) =>
            fail ? throw new InvalidOperationException("backend startup failed") : true;
        public void Close() { }
    }
}
