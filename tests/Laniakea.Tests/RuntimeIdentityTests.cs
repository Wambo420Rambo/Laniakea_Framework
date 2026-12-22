using System.Text.Json.Nodes;
using Laniakea.Bridge;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>
/// The technical names an app leaves behind, and the older names that still work.
/// <para>Runs in the exclusive lane: the tests write files and check the
/// process-wide defaults, so they must not overlap the frame-time tests.</para>
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class RuntimeIdentityTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"laniakea-identity-{Guid.NewGuid():N}");

    public RuntimeIdentityTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void The_defaults_are_neutral()
    {
        var identity = new RuntimeIdentity();
        Assert.Null(identity.AppId);
        Assert.Null(identity.InstanceKey);
        Assert.Null(identity.WindowClassPrefix);
        Assert.Null(identity.PipePrefix);
        Assert.Null(identity.LocalAppDataFolder);
        Assert.Equal("local.app", identity.MutexPrefix);
        Assert.Equal("settings.json", identity.SettingsFileName);
        Assert.Equal("error.log", identity.ErrorLogFileName);
        Assert.Equal(".app-data", identity.DataMarkerName);
        Assert.Equal(".app-shipped", identity.ShippedManifestName);
        Assert.Equal("app", identity.PicturePrefix);
        Assert.Equal(".app-write-", identity.WriteProbePrefix);
        Assert.Equal("APP_NO_DIALOGS", identity.DialogsEnvironmentVariable);
        identity.Validate();
    }

    [Fact]
    public void The_settings_file_follows_the_identity_unless_it_is_set()
    {
        var options = new LaniakeaOptions { Identity = new RuntimeIdentity { SettingsFileName = "prefs.json" } };
        Assert.Equal("prefs.json", options.SettingsFile);
        Assert.Equal("error.log", options.ErrorLogFileName);
        Assert.Equal("mine.json", new LaniakeaOptions { AutoSave = true, SettingsFile = "mine.json" }.SettingsFile);
    }

    [Theory]
    [InlineData("MutexPrefix", "")]
    [InlineData("AppId", "my-app")]
    [InlineData("SettingsFileName", "a/b")]
    [InlineData("ErrorLogFileName", "a\\b")]
    [InlineData("DataMarkerName", "")]
    [InlineData("PicturePrefix", "a:b")]
    [InlineData("WriteProbePrefix", "a/b")]
    [InlineData("PipePrefix", "a\\b")]
    [InlineData("LocalAppDataFolder", "a/b")]
    [InlineData("WindowClassPrefix", "")]
    public void A_name_that_cannot_work_is_refused(string property, string value)
    {
        var identity = new RuntimeIdentity();
        typeof(RuntimeIdentity).GetProperty(property)!.SetValue(identity, value);
        var error = Assert.Throws<InvalidOperationException>(identity.Validate);
        Assert.Contains(property, error.Message);
    }

    [Fact]
    public void The_per_user_folder_prefers_its_explicit_name_then_the_app_id()
    {
        Assert.EndsWith("my-app", DataFolder.PerUser("Ignored", new RuntimeIdentity { AppId = "my-app" }));
        Assert.EndsWith("special", DataFolder.PerUser("Ignored", new RuntimeIdentity { AppId = "my-app", LocalAppDataFolder = "special" }));
    }

    [Fact]
    public void A_title_becomes_a_safe_per_user_folder_name()
    {
        Assert.EndsWith("My Menu", DataFolder.PerUser("My Menu"));
        Assert.Equal(Path.GetDirectoryName(DataFolder.PerUser(new string(Path.GetInvalidFileNameChars()))),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    }

    [Fact]
    public void Files_go_to_the_per_user_folder_when_the_exe_folder_is_not_writable()
    {
        var exe = Path.Combine(_root, "exe");
        var user = Path.Combine(_root, "user");
        Directory.CreateDirectory(Path.Combine(exe, "configs"));
        File.WriteAllText(Path.Combine(exe, "my-settings.json"), "old");
        File.WriteAllText(Path.Combine(exe, "configs", "Legit.json"), "cfg");

        Assert.Equal(Path.Combine(exe, "my-settings.json"), DataFolder.Resolve("my-settings.json", exe, user, _ => true));

        var settings = DataFolder.Resolve("my-settings.json", exe, user, _ => false);
        Assert.Equal(Path.Combine(user, "my-settings.json"), settings);
        Assert.Equal("old", File.ReadAllText(settings)); // taken along once
        var configs = DataFolder.Resolve("configs", exe, user, _ => false);
        Assert.Equal("cfg", File.ReadAllText(Path.Combine(configs, "Legit.json")));

        File.WriteAllText(settings, "new");
        DataFolder.Resolve("my-settings.json", exe, user, _ => false);
        Assert.Equal("new", File.ReadAllText(settings)); // never copied over again

        // The choice sticks: a later start that could write next to the exe (run as administrator) stays per-user.
        Assert.True(File.Exists(Path.Combine(user, DataFolder.MarkerName)));
        Assert.Equal(settings, DataFolder.Resolve("my-settings.json", exe, user, _ => true));
        Assert.Equal(configs, DataFolder.Resolve("configs", exe, user, _ => true));

        var rooted = Path.Combine(_root, "x.json");
        Assert.Equal(rooted, DataFolder.Resolve(rooted, exe, user, _ => false));
    }

    [Fact]
    public void A_folder_that_cannot_hold_a_file_is_not_writable()
    {
        Assert.True(DataFolder.IsWritable(_root));
        var file = Path.Combine(_root, "a-file");
        File.WriteAllText(file, "");
        Assert.False(DataFolder.IsWritable(Path.Combine(file, "below")));
        Assert.Empty(Directory.GetFiles(_root, ".app-write-*"));
    }

    [Fact]
    public void Another_app_with_the_same_title_keeps_its_own_exe_folder()
    {
        var protectedExe = Path.Combine(_root, "program-files");
        var portableExe = Path.Combine(_root, "portable");
        var user = Path.Combine(_root, "user");
        Directory.CreateDirectory(portableExe);

        var moved = DataFolder.Resolve("my-settings.json", protectedExe, user, _ => false);
        Assert.Equal(Path.Combine(user, "my-settings.json"), moved);

        // The portable copy can write next to its exe: it stays there.
        Assert.Equal(Path.Combine(portableExe, "my-settings.json"),
            DataFolder.Resolve("my-settings.json", portableExe, user, _ => true));
        // The installed one, run as administrator later, stays per-user.
        Assert.Equal(moved, DataFolder.Resolve("my-settings.json", protectedExe, user, _ => true));
        Assert.True(DataFolder.Marks(Path.Combine(user, DataFolder.MarkerName), protectedExe + "\\"));
    }

    [Fact]
    public void A_marker_from_before_without_folders_is_not_followed()
    {
        var exe = Path.Combine(_root, "exe");
        var user = Path.Combine(_root, "user");
        Directory.CreateDirectory(user);
        File.WriteAllText(Path.Combine(user, DataFolder.MarkerName), "Laniakea keeps this app's settings in this folder.\n");
        Assert.Equal(Path.Combine(exe, "s.json"), DataFolder.Resolve("s.json", exe, user, _ => true));

        // Once this exe has to move, the marker is rewritten with its folder.
        DataFolder.Resolve("s.json", exe, user, _ => false);
        Assert.Equal(Path.Combine(user, "s.json"), DataFolder.Resolve("s.json", exe, user, _ => true));
    }

    [Fact]
    public void The_themes_folder_is_placed_like_the_settings_file()
    {
        Assert.Null(new LaniakeaOptions().ThemesPath()); // off unless asked for
        // The executable directory may be read-only or selected for per-user
        // storage by a marker. What matters is that both paths select the same root.
        var options = new LaniakeaOptions { AutoSave = true, ThemesFolder = "themes" };
        Assert.Equal(Path.Combine(Path.GetDirectoryName(options.SettingsPath()!)!, "themes"), options.ThemesPath());
        var rooted = Path.Combine(_root, "my-themes");
        Assert.Equal(rooted, new LaniakeaOptions { ThemesFolder = rooted }.ThemesPath());
        Assert.Null(new LaniakeaOptions { ThemesFolder = null }.ThemesPath());
    }

    // Two different apps with the default title must not share settings, configs or share codes.
    [Fact]
    public void The_neutral_default_title_gets_a_technical_name_from_the_exe()
    {
        var options = new LaniakeaOptions();
        var technical = DataFolder.TechnicalName(options.Title, options.EffectiveIdentity);
        Assert.NotEqual("Overlay", technical);
        Assert.Equal(technical, DataFolder.TechnicalName(options.Title, options.EffectiveIdentity));
        Assert.Equal(ShareCode.AppId(DataFolder.ShareName(options.Title, options.EffectiveIdentity)), options.AppId);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), technical),
            DataFolder.PerUser(options.Title, options.EffectiveIdentity));
    }

    [Fact]
    public void A_pipe_keeps_the_compatible_default_and_takes_a_neutral_prefix()
    {
        Assert.Equal("Laniakea.Bridge.Game", Wire.PipeName("Game"));
        Assert.Equal("Laniakea.Bridge.Game", Wire.PipeName("Game", " "));
        Assert.Equal("app.bridge.Game", Wire.PipeName("Game", "app.bridge"));
    }

    [Fact]
    public void Share_codes_use_the_neutral_prefix()
    {
        var json = new JsonObject { ["Fov"] = 90 };
        var code = ShareCode.EncodeFor(ShareCode.ConfigPrefix, "abc123", json);
        Assert.StartsWith("CFG1-abc123-", code);
        Assert.Null(ShareCode.DecodeAny([(ShareCode.ConfigPrefix, "abc123")], theme: false, code, out var read));
        Assert.Equal(90, read["Fov"]!.GetValue<int>());
    }

    [Fact]
    public void A_code_from_another_app_is_still_refused()
    {
        var code = ShareCode.EncodeFor(ShareCode.ConfigPrefix, "abc123", new JsonObject { ["Fov"] = 1 });
        Assert.Equal("That code is for a different app.",
            ShareCode.DecodeAny([(ShareCode.ConfigPrefix, "ffffff")], theme: false, code, out _));
    }

    [Fact]
    public void A_code_with_the_same_title_imports()
    {
        var sharing = new ConfigSharing(() => Enumerable.Empty<Row>(), ShareCode.AppId("Codes"));
        var code = ShareCode.Encode(ShareCode.ConfigPrefix, "Codes", new JsonObject { ["Fov"] = 10 });
        Assert.Null(sharing.Read(code, out var settings));
        Assert.Equal(10, settings["Fov"]!.GetValue<int>());
    }

    // The folder under the old title is the only migration source.
    [Fact]
    public void The_old_title_folder_is_the_migration_source()
    {
        var target = Path.Combine(_root, "per-user-target");

        var renamed = DataFolder.LegacyPerUserFolders("Bloodshed", target).ToList();
        Assert.Single(renamed);
        Assert.EndsWith(Path.DirectorySeparatorChar + "Bloodshed", renamed[0], StringComparison.Ordinal);
    }
}
