using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Laniakea.Tests;

/// <summary>Checks selected dependencies between resolved source types, including short names and aliases.</summary>
public sealed class ArchitectureTests
{
    private static readonly string Source = SourcePath();
    private static string SourcePath([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../../src/Laniakea"));

    private static readonly Lazy<HashSet<Edge>> Dependencies = new(ReadDependencies);
    private sealed record Edge(string From, string File, string To, string Type);

    private static HashSet<Edge> ReadDependencies()
    {
        var parse = new CSharpParseOptions(LanguageVersion.Preview);
        var trees = Directory.EnumerateFiles(Source, "*.cs", SearchOption.AllDirectories)
            .Where(file => FolderOf(file) is not ("obj" or "bin"))
            .Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), parse, file)).ToList();
        var menuProjectGlobals = """
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """;
        trees.Add(CSharpSyntaxTree.ParseText(menuProjectGlobals, parse, Path.Combine(Source, "GlobalUsings.g.cs")));
        // Include project-linked files with the logical folder the project gives them.
        var project = XDocument.Load(Path.Combine(Source, "Laniakea.csproj"));
        foreach (var item in project.Descendants("Compile"))
        {
            if (item.Attribute("Link")?.Value is not { } link) continue;
            var linked = Path.Combine(Source, NativePath(item.Attribute("Include")!.Value));
            trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(linked), parse, Path.Combine(Source, NativePath(link))));
        }

        var compilation = CSharpCompilation.Create("ArchitectureAnalysis", trees, References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
        return ReadEdges(compilation);
    }

    private static HashSet<Edge> ReadEdges(CSharpCompilation compilation)
    {
        var result = new HashSet<Edge>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var from = FolderOf(tree.FilePath);
            var file = Path.GetRelativePath(Path.Combine(Source, from), tree.FilePath).Replace('\\', '/');
            var semantic = compilation.GetSemanticModel(tree);
            foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                var symbol = semantic.GetSymbolInfo(name).Symbol;
                if (symbol is IAliasSymbol alias) symbol = alias.Target;
                var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
                if (type?.OriginalDefinition.DeclaringSyntaxReferences is not { Length: > 0 } declarations) continue;
                var to = FolderOf(declarations[0].SyntaxTree.FilePath);
                if (to == "" || to == from) continue;
                result.Add(new Edge(from, file, to, type.OriginalDefinition.Name));
            }
        }
        return result;
    }

    private static string NativePath(string projectPath) => projectPath.Replace('\\', Path.DirectorySeparatorChar);

    private static string FolderOf(string file)
    {
        if (!Path.IsPathFullyQualified(file)) return "";
        var relative = Path.GetRelativePath(Source, file);
        var separator = relative.IndexOf(Path.DirectorySeparatorChar);
        return separator < 0 || relative.StartsWith("..", StringComparison.Ordinal) ? "" : relative[..separator];
    }

    private static IEnumerable<MetadataReference> References()
    {
        var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator)
            .Concat(Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll"));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (path.Length == 0) continue;
            string? name;
            try { name = AssemblyName.GetAssemblyName(path).Name; }
            catch (BadImageFormatException) { continue; } // native cimgui is not a compilation reference
            if (name is null or "Laniakea" or "Laniakea.Bridge" || !seen.Add(name)) continue;
            yield return MetadataReference.CreateFromFile(path);
        }
    }

    public static TheoryData<string, string[]> Rules() => new()
    {
        { "Rendering", ["Host", "Overlay", "Shell", "Persistence", "Bridge", "Audio"] },
        { "Audio", ["Host", "Overlay", "Shell", "Rendering", "Persistence", "Bridge"] },
        { "Input", ["Host", "Overlay", "Shell", "Persistence", "Bridge"] },
        { "Persistence", ["Host", "Overlay", "Shell", "Rendering", "Bridge", "Audio"] },
        { "Model", ["Host", "Overlay", "Shell", "Bridge", "Audio"] },
        { "Lists", ["Host", "Overlay", "Shell", "Bridge", "Audio"] },
        { "Bridge", ["Overlay", "Shell", "Rendering", "Audio"] },
    };

    // Existing intentional seams are reviewed explicitly instead of being
    // hidden by how a namespace is spelled.
    private static readonly HashSet<Edge> Allowed =
    [
        // Rendering and input still use the current app's shared per-frame context.
        new("Rendering", "Anim.cs", "Host", "LaniakeaContext"),
        new("Rendering", "Fonts.cs", "Host", "LaniakeaContext"),
        new("Rendering", "Fonts.Glyphs.cs", "Host", "Notifications"),
        new("Rendering", "Interact.cs", "Host", "LaniakeaContext"),
        new("Rendering", "Painter.Text.cs", "Host", "LaniakeaContext"),
        new("Rendering", "TextCache.cs", "Host", "LaniakeaContext"),
        new("Rendering", "Textures.cs", "Host", "LaniakeaContext"),
        new("Rendering", "Textures.cs", "Persistence", "FileLimits"),
        new("Rendering", "Tooltip.cs", "Host", "LaniakeaContext"),
        new("Rendering", "UiScale.cs", "Host", "LaniakeaContext"),
        new("Input", "Interaction.cs", "Host", "LaniakeaContext"),
        // Search uses localization; typed operations share the bridge value parser.
        new("Model", "SearchIndex.cs", "Host", "LaniakeaContext"),
        new("Model", "SearchResult.cs", "Host", "LaniakeaContext"),
        new("Model", "TypeOps.Typed.cs", "Bridge", "BridgeText"),
        // Sound's default notice and shared bounded file reader.
        new("Audio", "SoundPlayer.cs", "Host", "Notifications"),
        new("Audio", "SoundPlayer.cs", "Persistence", "FileLimits"),
        // Public entry to the overlay and Win32 clipboard imports.
        new("Api", "LaniakeaApp.OverlayRun.cs", "Overlay", "LaniakeaOverlay"),
        new("Api", "Clipboard.cs", "Overlay", "Native"),
    ];

    [Theory]
    [MemberData(nameof(Rules))]
    public void A_lower_part_does_not_reach_up(string folder, string[] forbidden)
    {
        var broken = Dependencies.Value.Where(edge => edge.From == folder && forbidden.Contains(edge.To) && !Allowed.Contains(edge))
            .OrderBy(edge => edge.File).ThenBy(edge => edge.Type);
        Assert.True(!broken.Any(), string.Join("\n", broken));
    }

    [Fact]
    public void The_scan_sees_actual_dependencies_with_and_without_qualification()
    {
        Assert.Contains(Dependencies.Value, edge => edge is { From: "Persistence", To: "Model", Type: "MenuModel" });
        Assert.Contains(Dependencies.Value, edge => edge is { From: "Overlay", To: "Rendering" });
        Assert.Contains(new Edge("Model", "SearchIndex.cs", "Host", "LaniakeaContext"), Dependencies.Value);
        Assert.Contains(new Edge("Api", "LaniakeaApp.OverlayRun.cs", "Overlay", "LaniakeaOverlay"), Dependencies.Value);
    }

    [Fact]
    public void Exceptions_apply_only_to_their_exact_logical_file()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var trees = new[]
        {
            CSharpSyntaxTree.ParseText("namespace Laniakea.Host; internal class LaniakeaContext { }",
                path: Path.Combine(Source, "Host", "LaniakeaContext.cs"), cancellationToken: cancellation),
            CSharpSyntaxTree.ParseText("using C = Laniakea.Host.LaniakeaContext; class First { C? context; }",
                path: Path.Combine(Source, "Rendering", "Anim.cs"), cancellationToken: cancellation),
            CSharpSyntaxTree.ParseText("using C = Laniakea.Host.LaniakeaContext; class Second { C? context; }",
                path: Path.Combine(Source, "Rendering", "Independent", "Anim.cs"), cancellationToken: cancellation),
        };
        var compilation = CSharpCompilation.Create("ArchitectureException", trees,
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var edges = ReadEdges(compilation);
        Assert.Contains(new Edge("Rendering", "Anim.cs", "Host", "LaniakeaContext"), edges);
        Assert.Equal(new Edge("Rendering", "Independent/Anim.cs", "Host", "LaniakeaContext"),
            Assert.Single(edges, edge => !Allowed.Contains(edge)));
    }

    [Fact]
    public void Every_documented_exception_still_exists() =>
        Assert.All(Allowed, edge => Assert.Contains(edge, Dependencies.Value));

    [Fact]
    public void Only_the_host_or_an_explicit_platform_entry_point_reaches_the_overlay()
    {
        var outside = Dependencies.Value.Where(edge => edge.To == "Overlay" && edge.From is not ("Overlay" or "Host")
            && !Allowed.Contains(edge));
        Assert.Empty(outside);
    }

    [Fact]
    public void The_game_side_depends_on_nothing_but_the_base_library()
    {
        var references = typeof(Laniakea.Bridge.LaniakeaLink).Assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();
        Assert.Equal(["netstandard"], references);
    }
}