using Laniakea.Builtin;

namespace Laniakea.Tests;

/// <summary>One case-insensitive page-name rule, including Laniakea UI's own Configs and Theme pages.</summary>
public class PageNameTests
{
    private sealed class ConfigsClash
    {
        [Page("configs")]
        [Toggle] public bool On;
    }

    private sealed class ThemeClash
    {
        [Page("theme")]
        [Toggle] public bool On;
    }

    [Theory]
    [InlineData(typeof(ConfigsClash), "Configs")]
    [InlineData(typeof(ThemeClash), "Theme")]
    public void A_developer_page_colliding_with_Laniakeas_own_page_is_refused_during_Combine(Type type, string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"laniakea-pages-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var settings = Activator.CreateInstance(type, nonPublic: true)!;
            var options = new LaniakeaOptions
            {
                ConfigsFolder = Path.Combine(folder, "configs"),
                AutoSave = true, SettingsFile = Path.Combine(folder, "settings.json"),
                ThemesFolder = Path.Combine(folder, "themes"),
                ConfigsPage = true,
                ThemePage = true,
            };

            var error = Assert.Throws<InvalidOperationException>(() => MenuSetup.Build(settings, options));

            Assert.Contains($"There is already a page called \"{name}\"", error.Message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
