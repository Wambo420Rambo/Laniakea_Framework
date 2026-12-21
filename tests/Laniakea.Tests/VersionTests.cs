using System.Text.RegularExpressions;

namespace Laniakea.Tests;

/// <summary>One version everywhere: the build props, the template and the docs.</summary>
public class VersionTests
{
    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    [Fact]
    public void The_template_asks_for_the_version_being_packed()
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var template = File.ReadAllText(Path.Combine(Root(), "templates", "Laniakea.Templates", "content", "laniakea", ".template.config", "template.json"));
        var version = Regex.Match(props, "<LaniakeaVersion>([^<]+)</LaniakeaVersion>").Groups[1].Value;
        Assert.NotEmpty(version);
        Assert.Contains($"\"defaultValue\": \"{version}\"", template);
    }

    [Fact]
    public void Every_package_takes_the_shared_version()
    {
        foreach (var project in new[] { "src/Laniakea/Laniakea.csproj", "src/Laniakea.Bridge/Laniakea.Bridge.csproj", "templates/Laniakea.Templates/Laniakea.Templates.csproj" })
            Assert.Contains("<Version>$(LaniakeaVersion)</Version>", File.ReadAllText(Path.Combine(Root(), project)));
    }

    [Fact]
    public void Installation_tutorial_and_showcase_name_the_stable_package_version()
    {
        var stable = StableVersion();
        var text = File.ReadAllText(Path.Combine(Root(), "docs-site/docs/getting-started/installation.md"));
        Assert.Contains($"dotnet new install Laniakea.Templates@{stable}", text);
        Assert.Contains($"dotnet add package Laniakea --version {stable}", text);
        Assert.Contains($"dotnet add package Laniakea.Bridge --version {stable}", text);
        var tutorial = File.ReadAllText(Path.Combine(Root(), "docs-site/docs/getting-started/bepinex.mdx"));
        Assert.Contains($"<PackageReference Include=\"Laniakea.Bridge\" Version=\"{stable}\" />", tutorial);
        var showcase = File.ReadAllText(Path.Combine(Root(), "docs-site/src/pages/showcase.js"));
        Assert.Contains($">{stable} template</Link>", showcase);
    }

    [Fact]
    public void Readme_copied_into_release_archives_defers_package_pins_to_the_installation_guide()
    {
        var text = File.ReadAllText(Path.Combine(Root(), "README.md"));
        Assert.Contains("dotnet new install Laniakea.Templates", text);
        Assert.Contains("dotnet add package Laniakea", text);
        Assert.Contains("dotnet add package Laniakea.Bridge", text);
        Assert.DoesNotContain("dotnet new install Laniakea.Templates@", text);
        Assert.DoesNotMatch(@"dotnet add package Laniakea(?:\.Bridge)? --version\b", text);
        Assert.Contains("https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation", text);
    }

    [Fact]
    public void Bridge_tutorial_names_the_starter_and_is_linked_from_the_overview()
    {
        var root = Root();
        var tutorial = File.ReadAllText(Path.Combine(root, "docs-site/docs/getting-started/bepinex.mdx"));
        var overview = File.ReadAllText(Path.Combine(root, "docs-site/docs/bridge/overview.mdx"));
        Assert.Contains("samples/Laniakea.BepInEx.Menu/Laniakea.BepInEx.Menu.csproj", tutorial);
        Assert.Contains("(../getting-started/bepinex.mdx)", overview);
    }

    private static string StableVersion() => File.ReadAllText(Path.Combine(Root(), "docs-site", "stable-version.txt")).Trim();

    [Fact]
    public void Shipping_instructions_include_native_and_managed_dependencies()
    {
        var doc = File.ReadAllText(Path.Combine(Root(), "docs-site/docs/features/shipping.mdx"));
        Assert.Contains("entire publish directory", doc);
        Assert.Contains("cimgui.dll", doc);
        Assert.Contains(".runtimeconfig.json", doc);
        Assert.DoesNotContain("Single-file exe +", doc);
    }

    [Fact]
    public void Docs_distinguish_public_feed_from_source_build()
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var version = Regex.Match(props, "<LaniakeaVersion>([^<]+)</LaniakeaVersion>").Groups[1].Value;
        var config = File.ReadAllText(Path.Combine(Root(), "docs-site", "docusaurus.config.js"));
        Assert.Contains($"const laniakeaVersion = '{version}';", config);
        var installation = File.ReadAllText(Path.Combine(Root(), "docs-site", "docs", "getting-started", "installation.md"));
        Assert.Contains($"published stable release, **{StableVersion()}**", installation);
        Assert.Contains("stable-version.txt", config);
        Assert.True(Version.Parse(StableVersion()) <= Version.Parse(version.Split('-')[0]));
        Assert.Contains("Requires 1.4.0 or later", File.ReadAllText(Path.Combine(Root(), "docs-site/docs/features/options.mdx")));
    }

    // release.ps1 dates "## Unreleased (<version>)" in the release commit and refuses a version without notes.
    [Fact]
    public void The_changelog_opens_with_the_version_being_built()
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var version = Regex.Match(props, "<LaniakeaVersion>([^<]+)</LaniakeaVersion>").Groups[1].Value;
        var first = File.ReadLines(Path.Combine(Root(), "CHANGELOG.md")).First(line => line.StartsWith("## ", StringComparison.Ordinal));
        Assert.Matches("^## (Unreleased \\(" + Regex.Escape(version) + "\\)|" + Regex.Escape(version) + " - \\d{4}-\\d{2}-\\d{2})$", first);
    }
}
