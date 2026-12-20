using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>One DataDirectory for every file, and the copy-or-path choice for pictures.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class StorageTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"laniakea-storage-{Guid.NewGuid():N}");

    public void Dispose()
    {
        new LaniakeaContext().MakeCurrent(); // no test after this should inherit the temp picture folder
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_data_directory_holds_every_relative_file()
    {
        var options = new LaniakeaOptions
        {
            DataDirectory = _root,
            SettingsFile = "settings.json",
            ConfigsFolder = "configs",
            ThemesFolder = "themes",
            LogFile = "app.log",
            AutoSave = true,
            ConfigsPage = true,
            ThemePage = true,
        };
        options.Validate();
        options.SettleFiles();

        Assert.Equal(Path.Combine(_root, "settings.json"), options.SettingsPath());
        Assert.Equal(Path.Combine(_root, "configs"), options.ConfigsPath());
        Assert.Equal(Path.Combine(_root, "app.log"), options.LogPath());
        Assert.Equal(Path.Combine(_root, "themes"), options.ThemesPath());
        Assert.Equal(Path.Combine(_root, "error.log"), options.ErrorLogPath());
        Assert.True(Directory.Exists(_root));
    }

    [Fact]
    public void A_data_directory_never_checks_the_host_folder()
    {
        var target = DataFolder.Resolve("settings.json", AppContext.BaseDirectory, Path.Combine(_root, "user"),
            _ => throw new InvalidOperationException("the host folder must not be checked"),
            shipped: false, markerName: DataFolder.MarkerName,
            shippedManifestName: new RuntimeIdentity().ShippedManifestName, root: _root);

        Assert.Equal(Path.Combine(_root, "settings.json"), target);
        Assert.Equal(Path.Combine(_root, "x.json"),
            DataFolder.Locate("x.json", AppContext.BaseDirectory, Path.Combine(_root, "user"),
                _ => throw new InvalidOperationException("the host folder must not be checked"),
                DataFolder.MarkerName, _root));
    }

    [Fact]
    public void A_picture_is_copied_into_the_picture_folder_and_saved_by_name()
    {
        var source = Path.Combine(_root, "meinbild.jpg");
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(source, [1, 2, 3]);
        MakeCurrent(new LaniakeaOptions
        {
            DataDirectory = _root,
            PictureFolder = "pics",
            ConfigsPage = false,
            ThemePage = false,
            AutoSave = false,
        });

        var saved = Pictures.Keep(source, "app-avatar");

        Assert.Equal("app-avatar.jpg", saved);
        var copy = Path.Combine(_root, "pics", "app-avatar.jpg");
        Assert.Equal([1, 2, 3], File.ReadAllBytes(copy));
        Assert.Equal(copy, Pictures.PathOf(saved));
    }

    [Fact]
    public void The_data_directory_is_the_default_picture_folder()
    {
        var source = Path.Combine(_root, "meinbild.jpg");
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(source, [1, 2, 3]);
        MakeCurrent(new LaniakeaOptions { DataDirectory = _root, ConfigsPage = false, ThemePage = false, AutoSave = false });

        var saved = Pictures.Keep(source, "app-avatar");

        Assert.Equal("app-avatar.jpg", saved);
        Assert.True(File.Exists(Path.Combine(_root, "app-avatar.jpg")));
    }

    [Fact]
    public void StorePickedPictures_off_keeps_the_original_path()
    {
        var source = Path.Combine(_root, "meinbild.jpg");
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(source, [1, 2, 3]);
        MakeCurrent(new LaniakeaOptions
        {
            DataDirectory = _root,
            StorePickedPictures = false,
            ConfigsPage = false,
            ThemePage = false,
            AutoSave = false,
        });

        var saved = Pictures.Keep(source, "app-avatar");

        Assert.Equal(source, saved);
        Assert.Equal(source, Pictures.PathOf(saved));
        Assert.False(Directory.Exists(Path.Combine(_root, "pics")));
    }

    [Fact]
    public void A_full_picture_path_is_used_as_given()
    {
        var source = Path.Combine(_root, "meinbild.jpg");
        Directory.CreateDirectory(_root);
        File.WriteAllBytes(source, [1, 2, 3]);
        MakeCurrent(new LaniakeaOptions { ConfigsPage = false, ThemePage = false, AutoSave = false });

        Assert.Equal(source, Pictures.PathOf(source));
    }

    [Fact]
    public void A_blank_data_directory_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { DataDirectory = " " }.Validate());
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { PictureFolder = "" }.Validate());
    }

    [Fact]
    public void A_data_directory_path_cannot_escape_its_root()
    {
        Assert.Throws<InvalidOperationException>(() => DataFolder.CombineRoot(_root, Path.Combine("..", "outside.json")));
    }

    [Fact]
    public void An_update_to_the_shipped_themes_reaches_the_per_user_folder_without_losing_edits()
    {
        var exe = Path.Combine(_root, "exe");
        var user = Path.Combine(_root, "user");
        var shipped = Path.Combine(exe, "themes");
        Directory.CreateDirectory(shipped);
        File.WriteAllText(Path.Combine(shipped, "Red.json"), "red 1");
        File.WriteAllText(Path.Combine(shipped, "Blue.json"), "blue 1");

        var themes = DataFolder.Resolve("themes", exe, user, _ => false, shipped: true);
        Assert.Equal("red 1", File.ReadAllText(Path.Combine(themes, "Red.json")));
        File.WriteAllText(Path.Combine(themes, "Blue.json"), "blue, edited by the user");
        File.WriteAllText(Path.Combine(themes, "Mine.json"), "the user's own");

        // The app updates: Red and Blue change, Green is new.
        File.WriteAllText(Path.Combine(shipped, "Red.json"), "red 2");
        File.WriteAllText(Path.Combine(shipped, "Blue.json"), "blue 2");
        File.WriteAllText(Path.Combine(shipped, "Green.json"), "green 1");
        DataFolder.Resolve("themes", exe, user, _ => false, shipped: true);

        Assert.Equal("red 2", File.ReadAllText(Path.Combine(themes, "Red.json")));            // untouched copy: updated
        Assert.Equal("blue, edited by the user", File.ReadAllText(Path.Combine(themes, "Blue.json"))); // edited: kept
        Assert.Equal("green 1", File.ReadAllText(Path.Combine(themes, "Green.json")));        // new: copied
        Assert.Equal("the user's own", File.ReadAllText(Path.Combine(themes, "Mine.json")));  // the user's: kept

        // Not shipped (configs): copied once, as before.
        Directory.CreateDirectory(Path.Combine(exe, "configs"));
        File.WriteAllText(Path.Combine(exe, "configs", "A.json"), "a");
        var configs = DataFolder.Resolve("configs", exe, user, _ => false);
        File.WriteAllText(Path.Combine(exe, "configs", "B.json"), "b");
        DataFolder.Resolve("configs", exe, user, _ => false);
        Assert.False(File.Exists(Path.Combine(configs, "B.json")));
    }

    [Fact]
    public void Locating_a_file_writes_nothing_and_matches_resolving_it()
    {
        var exe = Path.Combine(_root, "exe");
        var user = Path.Combine(_root, "user");
        Directory.CreateDirectory(exe);
        File.WriteAllText(Path.Combine(exe, "s.json"), "old");

        var located = DataFolder.Locate("s.json", exe, user, _ => false);
        Assert.Equal(Path.Combine(user, "s.json"), located);
        Assert.False(Directory.Exists(user)); // no marker, no copy yet

        Assert.Equal(located, DataFolder.Resolve("s.json", exe, user, _ => false));
        Assert.Equal("old", File.ReadAllText(located));
        Assert.Equal(located, DataFolder.Locate("s.json", exe, user, _ => true)); // the marker now holds it
    }

    [Theory]
    [InlineData(@"\\attacker\share\x.png")]
    [InlineData(@"\\?\C:\x.png")]
    [InlineData("//attacker/share/x.png")]
    [InlineData("file://attacker/x.png")]
    [InlineData(@"/\attacker\share\x.png")]
    [InlineData(@"\/attacker\share\x.png")]
    [InlineData(@"  /\attacker/share/x.png")]
    public void A_network_or_device_picture_path_is_refused(string value)
    {
        Assert.True(PictureFiles.IsRemote(value));
        Assert.Null(Pictures.PathOf(value));
    }

    [Fact]
    public void A_local_picture_path_still_works()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "app-avatar.png"), Pictures.PathOf("app-avatar.png"));
        var rooted = Path.Combine(_root, "me.png");
        Assert.Equal(rooted, Pictures.PathOf(rooted));
    }

    // Build and make the context current, as Start would do before the first frame.
    private static void MakeCurrent(LaniakeaOptions options)
    {
        var setup = MenuSetup.Build(new Sample(), options);
        setup.Context.MakeCurrent();
    }
}
