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

    // A preview is only restored when the reference names it; release.ps1 raises these with Directory.Build.props.
    [Theory]
    [InlineData("docs-site/docs/getting-started/bepinex.mdx")]
    [InlineData("docs-site/docs/bridge/overview.mdx")]
    public void Package_references_in_the_docs_name_the_version_being_packed(string file)
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var version = Regex.Match(props, "<LaniakeaVersion>([^<]+)</LaniakeaVersion>").Groups[1].Value;
        var text = File.ReadAllText(Path.Combine(Root(), file));
        var named = Regex.Matches(text, @"Include=""Laniakea(\.Bridge)?"" Version=""([^""]+)""").Select(m => m.Groups[2].Value).ToList();
        Assert.NotEmpty(named);
        Assert.All(named, v => Assert.Equal(version, v));
    }

    [Fact]
    public void The_docs_name_the_version_being_packed()
    {
        var props = File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"));
        var version = Regex.Match(props, "<LaniakeaVersion>([^<]+)</LaniakeaVersion>").Groups[1].Value;
        var config = File.ReadAllText(Path.Combine(Root(), "docs-site", "docusaurus.config.js"));
        Assert.Contains($"const laniakeaVersion = '{version}';", config);
        var installation = File.ReadAllText(Path.Combine(Root(), "docs-site", "docs", "getting-started", "installation.md"));
        Assert.Contains($"The current version is **{version}**", installation);
    }
}
