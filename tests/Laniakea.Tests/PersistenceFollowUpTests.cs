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
    public void Clipboard_decodes_utf16_terminator_without_including_capacity_padding()
    {
        Assert.Equal("Hello, café", Clipboard.DecodeText("Hello, café\0\0".AsSpan()));
        Assert.Equal("", Clipboard.DecodeText("\0\0".AsSpan()));
    }
}
