using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Laniakea.Analyzers.Shapes;

namespace Laniakea.Tests;

/// <summary>The source generator run on its own (Roslyn's GeneratorDriver): what it writes, and that it caches.</summary>
public class GeneratorDriverTests
{
    private const string Usings = "using System; using System.Collections.Generic; using Laniakea;\n";
    private static readonly CSharpParseOptions Parse = new(LanguageVersion.Latest);

    private static CSharpCompilation Compile(params SyntaxTree[] trees)
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = trusted.Select(path => MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(LaniakeaMenu).Assembly.Location));
        return CSharpCompilation.Create("Gen", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static SyntaxTree Tree(string source, string path) => CSharpSyntaxTree.ParseText(Usings + source, Parse, path);

    private static GeneratorDriver Driver() => CSharpGeneratorDriver.Create([new ShapeGenerator().AsSourceGenerator()],
        parseOptions: Parse, driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    [Fact]
    public void The_generated_code_compiles_for_records_nullables_sets_dictionaries_and_saved_calls()
    {
        var compilation = Compile(Tree("""
            public record Point(string Name, int Count = 3) { public required float Weight { get; set; } }
            public class Data { public HashSet<string> Tags = []; public long? Big; public Dictionary<int, Point> ById = []; }
            public class S
            {
                [Saved] public List<Point> Points = [];
                [Saved] public Data More = new();
                [Toggle] public bool On { get; init; }
            }
            public static class Use { public static void Run(ILaniakeaApp app) => app.Saved("x", new List<Data>()); }
            """, "S.cs"));
        Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var problems, TestContext.Current.CancellationToken);
        Assert.Empty(problems);
        var errors = output.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        var generated = string.Join("\n", output.SyntaxTrees.Skip(1).Select(tree => tree.ToString()));
        Assert.Contains("LaniakeaShapes.Add<global::S>", generated);
        Assert.Contains("LaniakeaShapes.Constructor(typeof(global::Point)", generated);
        Assert.Contains("LaniakeaShapes.Items<long?, long>", generated);
        Assert.Contains("LaniakeaShapes.Items<global::System.Collections.Generic.HashSet<string>, string>", generated);
        Assert.Contains("LaniakeaShapes.Map<int, global::Point>", generated);
        Assert.Contains("LaniakeaShapes.Items<global::System.Collections.Generic.List<global::Data>, global::Data>", generated); // from the Saved call
    }

    [Fact]
    public void An_edit_that_touches_no_settings_class_leaves_every_output_cached()
    {
        var other = Tree("public class Other { public void M() { } }", "Other.cs");
        var compilation = Compile(Tree("public class S { [Toggle] public bool On; [Saved] public List<int> L = []; }", "S.cs"), other);
        var driver = Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = compilation.ReplaceSyntaxTree(other, Tree("public class Other { public void M() { var x = 1; } }", "Other.cs"));
        var result = driver.RunGenerators(edited, TestContext.Current.CancellationToken).GetRunResult().Results[0];

        var reasons = result.TrackedSteps[ShapeGenerator.ClassStep].SelectMany(step => step.Outputs).Select(output => output.Reason).ToList();
        Assert.NotEmpty(reasons);
        Assert.All(reasons, reason => Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
        Assert.All(result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs),
            output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    // F9: the generator looks at a class picked for its base list only when that list has a class,
    // and a base class's answer is reused; a class with no attributes of its own still gets its
    // shape from a settings base class, in this file or another.
    [Fact]
    public void A_class_gets_its_shape_from_a_settings_base_class_and_interface_only_classes_cost_nothing()
    {
        var noise = string.Join("\n", Enumerable.Range(0, 2000).Select(i =>
            $"public class Plain{i} : IDisposable, IComparable {{ [Obsolete] public int X; public void Dispose() {{ }} public int CompareTo(object o) => 0; }}"));
        var compilation = Compile(
            Tree("public class Base { [Toggle] public bool On; }", "Base.cs"),
            Tree("public class Child : Base, IDisposable { public void Dispose() { } }", "Child.cs"),
            Tree("public class Grandchild : Child { }", "Grandchild.cs"),
            Tree(noise, "Noise.cs"));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Driver().RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult();
        watch.Stop();

        var hints = result.Results[0].GeneratedSources.Select(source => source.HintName).ToList();
        Assert.Contains(hints, hint => hint.Contains("Child") && !hint.Contains("Grandchild"));
        Assert.Contains(hints, hint => hint.Contains("Grandchild"));
        Assert.Contains(hints, hint => hint.Contains("Base"));
        Assert.DoesNotContain(hints, hint => hint.Contains("Plain"));
        Assert.True(watch.ElapsedMilliseconds < 20_000, $"2,000 plain classes took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Two_classes_whose_names_look_alike_get_their_own_files()
    {
        var compilation = Compile(Tree("""
            namespace A { public class B { [Toggle] public bool X; } }
            public class A_B { [Toggle] public bool Y; }
            """, "S.cs"));
        var result = Driver().RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult();
        var hints = result.Results[0].GeneratedSources.Select(source => source.HintName).ToList();
        Assert.Equal(2, hints.Count);
        Assert.Equal(2, hints.Distinct().Count());
    }
}
