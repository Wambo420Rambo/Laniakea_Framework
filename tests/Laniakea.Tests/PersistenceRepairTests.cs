using Laniakea.Persistence;
using Laniakea.Model;

namespace Laniakea.Tests;

public sealed class PersistenceRepairTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "laniakea-state-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Legacy_migration_resumes_but_never_overwrites_or_resurrects_files()
    {
        var old = Path.Combine(_root, "old");
        var current = Path.Combine(_root, "current");
        var legacy = Path.Combine(old, "configs");
        var target = Path.Combine(current, "configs");
        Directory.CreateDirectory(Path.Combine(legacy, "child"));
        File.WriteAllText(Path.Combine(legacy, "old.json"), "legacy");
        File.WriteAllText(Path.Combine(legacy, "child", "nested.json"), "nested");
        using (File.Open(Path.Combine(legacy, "child", "nested.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            DataFolder.Resolve("configs", old, current, _ => false);

        Directory.CreateDirectory(target);
        var existing = Path.Combine(target, "old.json");
        File.WriteAllText(existing, "edited");
        Assert.Equal(target, DataFolder.Resolve("configs", old, current, _ => false));
        var nested = Path.Combine(target, "child", "nested.json");
        Assert.Equal("nested", File.ReadAllText(nested));
        Assert.Equal("edited", File.ReadAllText(existing));

        File.Delete(nested);
        DataFolder.Resolve("configs", old, current, _ => false);
        Assert.False(File.Exists(nested));
        Assert.True(File.Exists(Path.Combine(legacy, "child", "nested.json")));
    }

    [Fact]
    public void Settings_do_not_accept_colliding_hotkey_and_value_keys()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            LaniakeaMenu.Create(new CollidingSettings(), new() { AutoSave = false }));
        Assert.Contains("First.hotkey", error.Message);
    }

    [Fact]
    public void Timeout_status_clears_when_the_same_save_lands()
    {
        using var releaseWrite = new ManualResetEventSlim();
        var writer = new BackgroundWriter((path, json) =>
        {
            releaseWrite.Wait(TimeSpan.FromSeconds(10));
            BackgroundWriter.WriteFile(path, json);
        });
        var path = Path.Combine(_root, "settings.json");
        var file = new SettingsFile(MenuModel.Build(new OrdinarySettings()), path, null, writer: writer);
        try { Assert.False(file.Save()); }
        finally { releaseWrite.Set(); }
        Assert.True(file.WaitForWrites());
        Assert.True(File.Exists(path));
        Assert.Null(file.Problem);
        Assert.Equal("Saved", file.Status);
    }

    [Fact]
    public void Replacing_a_profile_picture_does_not_change_older_snapshots()
    {
        Directory.CreateDirectory(_root);
        var first = Path.Combine(_root, "first.png");
        var second = Path.Combine(_root, "second.png");
        var folder = Path.Combine(_root, "pictures");
        File.WriteAllBytes(first, [1]);
        File.WriteAllBytes(second, [2]);
        var old = Assert.IsType<string>(PictureFiles.StoreProfile(first, folder, "app-avatar"));
        var latest = Assert.IsType<string>(PictureFiles.StoreProfile(second, folder, "app-avatar"));
        Assert.NotEqual(old, latest);
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(folder, old)));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(folder, latest)));
        Assert.Equal(old, PictureFiles.StoreProfile(first, folder, "app-avatar"));
        Assert.Null(PictureFiles.StoreProfile(Path.Combine(_root, "missing.png"), folder, "app-avatar"));
    }

    [Theory]
    [InlineData(true, true, true, "create,open,write,close,destroy")]
    [InlineData(true, true, false, "create,open,write,close,destroy")]
    [InlineData(true, false, false, "create,open,destroy")]
    [InlineData(false, false, false, "create")]
    public void Clipboard_write_only_opens_with_a_valid_owner_and_releases_it(
        bool created, bool opened, bool written, string expected)
    {
        var owner = (IntPtr)123;
        var actions = new List<string>();
        var result = Clipboard.WriteWithOwner(
            () => { actions.Add("create"); return created ? owner : IntPtr.Zero; },
            handle => { Assert.Equal(owner, handle); actions.Add("open"); return opened; },
            () => actions.Add("close"),
            handle => { Assert.Equal(owner, handle); actions.Add("destroy"); },
            () => { actions.Add("write"); return written; });
        Assert.Equal(written, result);
        Assert.Equal(expected, string.Join(",", actions));
    }

    private sealed class OrdinarySettings
    {
        [Toggle] public bool Enabled = true;
    }

    private sealed class CollidingSettings
    {
        [Toggle(Hotkey = Key.F1)] public bool First;
        [Toggle, SavedAs("First.hotkey")] public bool Other;
    }
}
