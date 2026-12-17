using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class OccupiedMigrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "laniakea-occupied-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void An_occupied_destination_retries_only_required_settings_and_preserves_deleted_configs()
    {
        var old = Path.Combine(_root, "old");
        var current = Path.Combine(_root, "current");
        const string settings = "settings.json";
        var legacySettings = Path.Combine(old, settings);
        var currentSettings = Path.Combine(current, settings);
        Directory.CreateDirectory(Path.Combine(old, "configs"));
        Directory.CreateDirectory(current);
        File.WriteAllText(legacySettings, "legacy settings");
        File.WriteAllText(Path.Combine(old, "configs", "deleted.json"), "old config");
        File.WriteAllText(Path.Combine(current, "notes.txt"), "already here");

        using (File.Open(legacySettings, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => DataFolder.MigrateLegacyFolder(old, current, settings));
            Assert.False(File.Exists(currentSettings));
        }

        // A run with AutoSave disabled must not consume the unfinished migration.
        DataFolder.MigrateLegacyFolder(old, current, requiredSettings: null);
        Assert.False(File.Exists(currentSettings));

        DataFolder.MigrateLegacyFolder(old, current, settings);
        Assert.Equal("legacy settings", File.ReadAllText(currentSettings));
        Assert.False(File.Exists(Path.Combine(current, "configs", "deleted.json")));
        Assert.Equal("already here", File.ReadAllText(Path.Combine(current, "notes.txt")));
        Assert.Equal("done", File.ReadAllText(current + ".laniakea-migration"));

        File.Delete(currentSettings);
        DataFolder.MigrateLegacyFolder(old, current, settings);
        Assert.False(File.Exists(currentSettings));
    }

    [Fact]
    public void Already_existing_settings_win_without_importing_old_configs()
    {
        var old = Path.Combine(_root, "old");
        var current = Path.Combine(_root, "current");
        Directory.CreateDirectory(old);
        Directory.CreateDirectory(current);
        File.WriteAllText(Path.Combine(old, "settings.json"), "legacy settings");
        File.WriteAllText(Path.Combine(old, "old-config.json"), "legacy config");
        File.WriteAllText(Path.Combine(current, "settings.json"), "current settings");

        DataFolder.MigrateLegacyFolder(old, current, "settings.json");

        Assert.Equal("current settings", File.ReadAllText(Path.Combine(current, "settings.json")));
        Assert.False(File.Exists(Path.Combine(current, "old-config.json")));
    }
}
