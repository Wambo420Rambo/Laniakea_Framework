using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class PersistenceFollowUpTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "laniakea-followup-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Pending_settings_migration_blocks_startup_until_the_original_can_be_read()
    {
        const string name = "settings.json";
        var old = Path.Combine(_root, "old");
        var current = Path.Combine(_root, "current");
        var source = Path.Combine(old, name);
        var target = Path.Combine(current, name);
        Directory.CreateDirectory(old);
        File.WriteAllText(source, "original preferences");

        string Resolve() => DataFolder.Resolve(name, old, current, _ => false,
            shipped: false, DataFolder.MarkerName, ShippedFiles.ManifestName, requireComplete: true);

        using (File.Open(source, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => Resolve());
            Assert.False(File.Exists(target));
            Assert.Equal("pending", File.ReadAllText(target + ".laniakea-migration"));
        }

        Assert.Equal(target, Resolve());
        Assert.Equal("original preferences", File.ReadAllText(target));
        Assert.Equal("done", File.ReadAllText(target + ".laniakea-migration"));
        Assert.Equal("original preferences", File.ReadAllText(source));
    }

    [Fact]
    public void Ordinary_picture_snapshots_reuse_identical_content_and_preserve_earlier_assets()
    {
        Directory.CreateDirectory(_root);
        var first = Path.Combine(_root, "first.png");
        var second = Path.Combine(_root, "second.png");
        var folder = Path.Combine(_root, "pictures");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(second, [2]);
        var old = Assert.IsType<string>(PictureFiles.StoreSnapshot(first, folder, "app-background"));
        var latest = Assert.IsType<string>(PictureFiles.StoreSnapshot(second, folder, "app-background"));
        Assert.NotEqual(old, latest);
        Assert.Equal(old, PictureFiles.StoreSnapshot(first, folder, "app-background"));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(folder, old)));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(folder, latest)));
    }

    [Fact]
    public void Interrupted_theme_publication_preserves_the_old_asset_and_manifest_for_retry()
    {
        var old = Path.Combine(_root, "shipping");
        var current = Path.Combine(_root, "user");
        Directory.CreateDirectory(old);
        var source = Path.Combine(old, "theme.json");
        var target = Path.Combine(current, "theme.json");
        var manifest = Path.Combine(current, ShippedFiles.ManifestName);
        File.WriteAllText(source, "old theme");
        ShippedFiles.Sync(old, current);
        var oldManifest = File.ReadAllText(manifest);
        File.WriteAllText(source, "new theme");

        ShippedFiles.Sync(old, current, ShippedFiles.ManifestName,
            (path, stream) => BackgroundWriter.CopyFile(path, stream, overwrite: true,
                beforeMove: () => throw new IOException("simulated interruption")),
            BackgroundWriter.WriteFile);
        Assert.Equal("old theme", File.ReadAllText(target));
        Assert.Equal(oldManifest, File.ReadAllText(manifest));
        Assert.Empty(Directory.GetFiles(current, "*.tmp"));

        ShippedFiles.Sync(old, current);
        Assert.Equal("new theme", File.ReadAllText(target));
        Assert.NotEqual(oldManifest, File.ReadAllText(manifest));
    }

    [Fact]
    public void Interrupted_manifest_publication_is_repaired_on_the_next_sync()
    {
        var old = Path.Combine(_root, "shipping");
        var current = Path.Combine(_root, "user");
        Directory.CreateDirectory(old);
        var source = Path.Combine(old, "theme.json");
        var target = Path.Combine(current, "theme.json");
        var manifest = Path.Combine(current, ShippedFiles.ManifestName);
        File.WriteAllText(source, "old theme");
        ShippedFiles.Sync(old, current);
        var oldManifest = File.ReadAllText(manifest);
        File.WriteAllText(source, "new theme");

        ShippedFiles.Sync(old, current, ShippedFiles.ManifestName,
            (path, stream) => BackgroundWriter.CopyFile(path, stream, overwrite: true),
            (path, text) => BackgroundWriter.WriteFile(path, text,
                beforeMove: () => throw new IOException("simulated interruption")));
        Assert.Equal("new theme", File.ReadAllText(target));
        Assert.Equal(oldManifest, File.ReadAllText(manifest));

        ShippedFiles.Sync(old, current);
        Assert.NotEqual(oldManifest, File.ReadAllText(manifest));
    }

    [Fact]
    public void Interrupted_theme_manifest_is_recovered_even_when_the_package_has_moved_on()
    {
        var old = Path.Combine(_root, "shipping");
        var current = Path.Combine(_root, "user");
        Directory.CreateDirectory(old);
        var source = Path.Combine(old, "theme.json");
        var target = Path.Combine(current, "theme.json");
        File.WriteAllText(source, "first");
        ShippedFiles.Sync(old, current);
        File.WriteAllText(source, "second");
        ShippedFiles.Sync(old, current, ShippedFiles.ManifestName,
            (path, stream) => BackgroundWriter.CopyFile(path, stream, overwrite: true),
            (_, _) => throw new IOException("lost final manifest"));
        Assert.Equal("second", File.ReadAllText(target));

        File.WriteAllText(source, "third");
        ShippedFiles.Sync(old, current, ShippedFiles.ManifestName,
            (_, _) => throw new IOException("third revision did not land"),
            BackgroundWriter.WriteFile);
        Assert.Equal("second", File.ReadAllText(target));

        ShippedFiles.Sync(old, current);
        Assert.Equal("third", File.ReadAllText(target));
        File.WriteAllText(target, "user edit");
        File.WriteAllText(source, "fourth");
        ShippedFiles.Sync(old, current);
        Assert.Equal("user edit", File.ReadAllText(target));
    }

    [Fact]
    public void Recovery_does_not_claim_a_theme_edited_after_its_manifest_write_failed()
    {
        var old = Path.Combine(_root, "shipping");
        var current = Path.Combine(_root, "user");
        Directory.CreateDirectory(old);
        var source = Path.Combine(old, "theme.json");
        var target = Path.Combine(current, "theme.json");
        File.WriteAllText(source, "first");
        ShippedFiles.Sync(old, current);
        File.WriteAllText(source, "second");
        ShippedFiles.Sync(old, current, ShippedFiles.ManifestName,
            (path, stream) => BackgroundWriter.CopyFile(path, stream, overwrite: true),
            (_, _) => throw new IOException("lost final manifest"));

        File.WriteAllText(target, "my edited theme");
        File.WriteAllText(source, "third");
        ShippedFiles.Sync(old, current);
        Assert.Equal("my edited theme", File.ReadAllText(target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_locked_optional_legacy_file_does_not_prevent_startup(bool rootedSettings)
    {
        var source = Path.Combine(_root, "legacy");
        var target = Path.Combine(_root, "current");
        Directory.CreateDirectory(source);
        var log = Path.Combine(source, "recent.log");
        File.WriteAllText(log, "old log");
        File.WriteAllText(Path.Combine(source, "settings.json"), "old preferences");
        var rooted = Path.Combine(_root, "explicit.json");
        File.WriteAllText(rooted, "explicit preferences");

        using (File.Open(log, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            DataFolder.MigrateLegacyFolder(source, target, rootedSettings ? rooted : "settings.json");
            Assert.Equal("explicit preferences", File.ReadAllText(rooted));
            if (!rootedSettings) Assert.Equal("old preferences", File.ReadAllText(Path.Combine(target, "settings.json")));
            Assert.False(File.Exists(Path.Combine(target, "recent.log")));
        }

        DataFolder.MigrateLegacyFolder(source, target, rootedSettings ? rooted : "settings.json");
        Assert.Equal("old log", File.ReadAllText(Path.Combine(target, "recent.log")));
    }

    [Fact]
    public void Legacy_folder_blocks_only_until_its_required_settings_can_be_read()
    {
        var source = Path.Combine(_root, "legacy");
        var target = Path.Combine(_root, "current");
        Directory.CreateDirectory(source);
        var settings = Path.Combine(source, "settings.json");
        var log = Path.Combine(source, "recent.log");
        File.WriteAllText(settings, "old preferences");
        File.WriteAllText(log, "old log");
        using (File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<IOException>(() => DataFolder.MigrateLegacyFolder(source, target, "settings.json"));

        using (File.Open(log, FileMode.Open, FileAccess.Read, FileShare.None))
            DataFolder.MigrateLegacyFolder(source, target, "settings.json");

        Directory.Move(source, Path.Combine(_root, "offline"));
        DataFolder.MigrateLegacyFolder(source, target, "settings.json");
        Assert.Equal("old preferences", File.ReadAllText(Path.Combine(target, "settings.json")));
    }

    [Fact]
    public void Clipboard_decodes_utf16_terminator_without_including_capacity_padding()
    {
        Assert.Equal("Hello, café", Clipboard.DecodeText("Hello, café\0\0".AsSpan()));
        Assert.Equal("", Clipboard.DecodeText("\0\0".AsSpan()));
    }
}
