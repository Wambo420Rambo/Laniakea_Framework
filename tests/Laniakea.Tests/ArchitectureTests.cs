using System.Text.RegularExpressions;

namespace Laniakea.Tests;

/// <summary>
/// Which parts of the library may depend on which. Read from the source: a file
/// depends on a namespace when it names it (a using or a qualified name).
/// </summary>
public sealed partial class ArchitectureTests
{
    private static readonly string Source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Laniakea"));

    [GeneratedRegex(@"\bLaniakea\.(?<ns>[A-Z][A-Za-z]+)\b")]
    private static partial Regex Named();

    // The namespaces a folder's code names, comments and its own namespace line left out.
    private static Dictionary<string, List<string>> Uses(string folder)
    {
        var found = new Dictionary<string, List<string>>();
        foreach (var file in Directory.GetFiles(Path.Combine(Source, folder), "*.cs", SearchOption.AllDirectories))
        {
            foreach (var raw in File.ReadLines(file))
            {
                var line = raw.Trim();
                if (line.StartsWith("namespace ", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line[..comment];
                foreach (Match match in Named().Matches(line))
                {
                    var ns = match.Groups["ns"].Value;
                    if (!found.TryGetValue(ns, out var files)) found[ns] = files = [];
                    files.Add(Path.GetFileName(file));
                }
            }
        }

        return found;
    }

    public static TheoryData<string, string[]> Rules() => new()
    {
        // Win32, DirectX and the overlay window stay behind the host.
        { "Rendering", ["Host", "Overlay", "Shell", "Persistence", "Bridge", "Audio"] },
        { "Audio", ["Host", "Overlay", "Shell", "Rendering", "Persistence", "Bridge"] },
        { "Input", ["Host", "Overlay", "Shell", "Persistence", "Bridge"] },
        // Settings files and the settings model know nothing of windows, frames or the game.
        { "Persistence", ["Host", "Overlay", "Shell", "Rendering", "Bridge", "Audio"] },
        { "Model", ["Host", "Overlay", "Shell", "Bridge", "Audio"] },
        { "Lists", ["Host", "Overlay", "Shell", "Bridge", "Audio"] },
        // The bridge talks to the menu through hooks, never to the window or the drawing.
        { "Bridge", ["Overlay", "Shell", "Rendering", "Audio"] },
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public void A_lower_part_does_not_reach_up(string folder, string[] forbidden)
    {
        var uses = Uses(folder);
        var broken = forbidden.Where(uses.ContainsKey)
            .Select(ns => $"{folder} → Laniakea.{ns} ({string.Join(", ", uses[ns].Distinct())})").ToList();
        Assert.True(broken.Count == 0, string.Join("\n", broken));
    }

    [Fact]
    public void The_scan_sees_the_dependencies_that_are_there()
    {
        Assert.Contains("Model", Uses("Persistence").Keys);
        Assert.Contains("Rendering", Uses("Overlay").Keys);
    }

    [Fact]
    public void Only_the_host_names_the_overlay()
    {
        var outside = Directory.GetDirectories(Source)
            .Select(Path.GetFileName)
            .Where(folder => folder is not ("Overlay" or "Host" or "bin" or "obj"))
            .Where(folder => Uses(folder!).ContainsKey("Overlay"))
            .ToList();
        Assert.Empty(outside);
    }

    [Fact]
    public void The_game_side_depends_on_nothing_but_the_base_library()
    {
        var references = typeof(Laniakea.Bridge.LaniakeaLink).Assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();
        Assert.Equal(["netstandard"], references);
    }
}
