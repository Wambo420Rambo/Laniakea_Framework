using Laniakea.Builtin;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Tests;

public sealed class DiagnosticsPrivacyTests
{
    private sealed class Sample
    {
        [Toggle] public bool Enabled;
    }

    [Theory]
    [InlineData("EXE")]
    [InlineData("PerUser")]
    [InlineData("DataDirectory")]
    [InlineData("SettingsFile")]
    public void Settings_paths_are_safe_on_screen_and_in_the_support_summary(string kind)
    {
        var userData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var customRoot = Path.Combine(Path.GetTempPath(), "Alice", "PrivateCompany");
        var path = kind switch
        {
            "EXE" => Path.Combine(AppContext.BaseDirectory, "Alice-PrivateCompany.json"),
            "PerUser" => Path.Combine(userData, "Alice", "PrivateCompany", "settings.json"),
            "DataDirectory" => Path.Combine(customRoot, "data", "settings.json"),
            _ => Path.Combine(customRoot, "Alice-PrivateCompany.json"),
        };
        var file = new SettingsFile(MenuModel.Build(new Sample()), path, null)
        {
            DataDirectoryRoot = kind == "DataDirectory" ? customRoot : null,
        };
        var screen = LogPage.SettingsLocationLabel(path, file.DataDirectoryRoot);
        if (kind == "DataDirectory") Assert.StartsWith("Data directory", screen);
        var copied = LogPage.TechnicalDiagnostics(file, null);

        foreach (var value in new[] { screen, copied })
        {
            Assert.DoesNotContain("Alice", value);
            Assert.DoesNotContain("PrivateCompany", value);
            Assert.DoesNotContain(path, value);
        }
        Assert.Equal(kind is "EXE" or "SettingsFile" ? "Custom settings file" : "settings.json",
            LogPage.SettingsPathLabel(path));
        Assert.Equal("No file", LogPage.StorageLocation(null));
        Assert.Equal("App folder", LogPage.StorageLocation(Path.Combine(AppContext.BaseDirectory, "private.json")));
    }
}
