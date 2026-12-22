using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Laniakea.Analyzers;

namespace Laniakea.Tests;

/// <summary>The compile-time checks (LUI001-008) on small settings classes.</summary>
public class AnalyzerTests
{
    private static async Task<string[]> Ids(string source, string? publishProperty = null)
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = trusted.Select(path => MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(LaniakeaMenu).Assembly.Location));
        var compilation = CSharpCompilation.Create("Check",
            [CSharpSyntaxTree.ParseText("using System; using System.Collections.Generic; using System.Runtime.CompilerServices; using Laniakea;\n" + source)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new BuildOptions(publishProperty));
        var found = await compilation.WithAnalyzers([new SettingsAnalyzer()], options).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return [.. found.Select(d => d.Id + ": " + d.GetMessage())];
    }

    private sealed class BuildOptions(string? publishProperty) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions => new Flags(publishProperty);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Flags(null);
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Flags(null);

        private sealed class Flags(string? publishProperty) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                value = publishProperty is not null && key == "build_property." + publishProperty ? "true" : "";
                return value.Length > 0;
            }
        }
    }

    [Theory]
    [InlineData("PublishTrimmed")]
    [InlineData("PublishAot")]
    public async Task Unsupported_saved_containers_warn_only_without_reflection(string property)
    {
        const string source = """
            public sealed class Data
            {
                [Saved] public List<Stack<int>> History = new();
                [Saved] public Queue<string> Recent = new();
                public Stack<string> Unrelated = new();
                public void Open(ILaniakeaApp app)
                {
                    app.Saved("grid", new int[2, 2]);
                    app.Saved("good", new Dictionary<string, Queue<int?>>());
                    app.Saved("other", new LinkedList<int>());
                }
            }
            """;
        Assert.Empty(await Ids(source));
        var found = await Ids(source, property);
        Assert.Equal(3, found.Length);
        Assert.All(found, message => Assert.StartsWith("LUI008:", message));
        Assert.Contains(found, message => message.Contains("Stack<int>"));
        Assert.Contains(found, message => message.Contains("LinkedList<int>"));
    }

    [Theory]
    [InlineData("PublishTrimmed")]
    [InlineData("PublishAot")]
    public async Task Trimmed_app_warns_at_unsupported_roots_but_not_for_supported_or_unused_classes(string publishProperty)
    {
        const string source = """
            public class Generic<T> { [Toggle] public bool Toggle; }
            public class Supported : Generic<int> { }
            public partial class Split { }
            public partial class Split { [Toggle] public bool On; }
            public static class Host
            {
                private class Hidden { [Toggle] public bool On; }
                internal class Visible { [Toggle] public bool On; }
                private class NotUsed { [Toggle] public bool On; }
                public static void Open()
                {
                    LaniakeaMenu.Create(new Generic<int>());
                    LaniakeaMenu.Run(new Hidden());
                    LaniakeaMenu.Create(new Visible());
                    LaniakeaMenu.Create(new Supported());
                    LaniakeaMenu.Create(new Split());
                }
            }
            """;
        Assert.Empty(await Ids(source));
        var found = await Ids(source, publishProperty);
        Assert.Equal(2, found.Length);
        Assert.Contains(found, d => d.StartsWith("LUI007:") && d.Contains("Generic<int>"));
        Assert.Contains(found, d => d.StartsWith("LUI007:") && d.Contains("Hidden"));
    }

    [Fact]
    public async Task Aot_warns_for_nameable_settings_with_ungeneratable_inherited_callback()
    {
        var found = await Ids("""
            public class GenericBase<T>
            {
                [Toggle(OnChange = nameof(Refresh))] public bool On;
                private void Refresh(bool value) { }
            }
            public class Derived : GenericBase<int> { }
            public static class Host
            {
                public static void Open()
                {
                    LaniakeaMenu.Create(new Derived());
                    LaniakeaMenu.Create<object>(new Derived());
                }
            }
            """, "PublishAot");
        Assert.Equal(2, found.Length);
        Assert.All(found, d => Assert.True(d.StartsWith("LUI007:") && d.Contains("Derived"), d));
    }
    [Fact]
    public async Task Aot_does_not_reject_an_abstract_static_type_with_generated_instances()
    {
        var found = await Ids("""
            public abstract class BaseSettings { [Toggle] public bool On; }
            public sealed class ConcreteSettings : BaseSettings { }
            public abstract class GenericBase<T> { [Toggle] public bool On; }
            public sealed class ConcreteGenericSettings : GenericBase<int> { }
            public static class Host
            {
                public static void Open()
                {
                    BaseSettings settings = new ConcreteSettings();
                    LaniakeaMenu.Create(settings);
                    LaniakeaMenu.Create<BaseSettings>(new ConcreteSettings());

                    GenericBase<int> generic = new ConcreteGenericSettings();
                    LaniakeaMenu.Create(generic);
                }
            }
            """, "PublishAot");
        Assert.Empty(found);
    }

    [Fact]
    public async Task Aot_does_not_infer_an_exact_runtime_type_for_a_nonsealed_alias()
    {
        var found = await Ids("""
            public class GenericBase<T> { [Toggle] public bool On; }
            public sealed class Supported : GenericBase<int> { }
            public sealed class Unsupported<T> { [Toggle] public bool On; }
            public static class Host
            {
                public static void Open()
                {
                    GenericBase<int> alias = new Supported();
                    LaniakeaMenu.Create(alias);
                    Unsupported<int> known = new Unsupported<int>();
                    LaniakeaMenu.Create(known);
                    LaniakeaMenu.Create(new GenericBase<int>());
                }
            }
            """, "PublishAot");
        Assert.Equal(2, found.Length);
        Assert.Contains(found, d => d.StartsWith("LUI007:") && d.Contains("Unsupported<int>"));
        Assert.Single(found, d => d.Contains("GenericBase<int>"));
    }

    [Fact]
    public async Task A_correct_settings_class_has_no_warnings()
    {
        var found = await Ids("""
            public class S
            {
                [Section("Main", ShowIf = "!" + nameof(Hidden))]
                [Toggle] public bool Esp;
                [Toggle] public bool Hidden;
                [Slider(0, 100, ShowIf = nameof(Esp), EnableIf = "!Hidden", OnChange = nameof(RangeChanged))] public float Range = 10;
                [Slider(0, 1, OptionsOf = nameof(Esp), OnChange = nameof(Ping))] public float Alpha = 1;
                [Dropdown(ItemsFrom = nameof(Profiles))] public string Profile = "";
                [ListOf(typeof(Point), TitleFrom = nameof(Point.Name))] public List<Point> Points = [];
                public IEnumerable<string> Profiles => new[] { "a" };
                private void RangeChanged(float value) { }
                private void Ping() { }
            }
            public class Point { [Text] public string Name = ""; }
            """);
        Assert.Empty(found);
    }

    // Audit N35: a write-only TitleFrom is reported at build time, as the menu refuses it at start.
    [Fact]
    public async Task A_write_only_TitleFrom_is_reported()
    {
        var found = await Ids("""
            public class S
            {
                [ListOf(typeof(Point), TitleFrom = nameof(Point.Label))] public List<Point> Points = [];
            }
            public class Point { public string Label { set { } } }
            """);
        Assert.Single(found, d => d.StartsWith("LUI005:"));
    }
    [Fact]
    public async Task Wrong_names_are_reported_with_the_same_words_as_at_start_up()
    {
        var found = await Ids("""
            public class S
            {
                [Toggle] public bool Esp;
                public int Count;
                [Slider(0, 100, ShowIf = "Espp")] public float A;
                [Slider(0, 100, EnableIf = nameof(Count))] public float B;
                [Slider(0, 100, OnChange = "Missing")] public float C;
                [Slider(0, 100, OnChange = nameof(TakesInt))] public float D;
                [Slider(0, 100, OptionsOf = nameof(Count))] public float E;
                [Dropdown(ItemsFrom = nameof(Count))] public string F = "";
                [ListOf(typeof(Point), TitleFrom = "Title")] public List<Point> G = [];
                [Section("X", ShowIf = "Nope")] [Toggle] public bool H;
                private void TakesInt(int value) { }
            }
            public class Point { [Text] public string Name = ""; }
            """);
        Assert.Equal(new[]
        {
            "LUI001: ShowIf = \"Espp\", but S has no public field or property called Espp",
            "LUI001: EnableIf = \"Count\", but S.Count isn't a bool (it is int)",
            "LUI002: OnChange = \"Missing\", but S has no method Missing() or Missing(float value)",
            "LUI002: OnChange = \"TakesInt\", but S has no method TakesInt() or TakesInt(float value)",
            "LUI003: OptionsOf = \"Count\", but S has no member Count with a control attribute",
            "LUI004: ItemsFrom = \"Count\", but S has no property, field or method Count that gives strings (IEnumerable<string>)",
            "LUI005: TitleFrom = \"Title\", but Point has no public string field or property Title",
            "LUI001: ShowIf = \"Nope\", but S has no public field or property called Nope",
        }.Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [InlineData("void Hook(ref bool value) { }")]
    [InlineData("void Hook(in bool value) { }")]
    [InlineData("void Hook(out bool value) { value = false; }")]
    [InlineData("void Hook<T>() { }")]
    public async Task OnChange_warns_for_callbacks_the_menu_cannot_invoke(string callback)
    {
        var found = await Ids("public class S { [Toggle(OnChange = nameof(Hook))] public bool On; " + callback + " }");
        Assert.StartsWith("LUI002:", Assert.Single(found));
    }

    [Fact]
    public async Task A_custom_attribute_without_the_callers_file_and_line_is_reported()
    {
        var found = await Ids("""
            public sealed class WheelControl : Control<float> { public override void Draw(ControlContext context, ref float value) { } }
            public sealed class GoodAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute<WheelControl>(line, file);
            public sealed class LineOnlyAttribute([CallerLineNumber] int line = 0) : ControlAttribute<WheelControl>(line);
            """);
        Assert.Equal(["LUI006: LineOnlyAttribute doesn't pass [CallerLineNumber] and [CallerFilePath] to ControlAttribute, so its rows can appear out of order"], found);
    }

    [Fact]
    public async Task An_array_argument_like_ZonePicker_Zones_keeps_the_checks_running()
    {
        // TypedConstant.Value throws for arrays; that crash used to switch off every check in the class.
        var found = await Ids("""
            public class S
            {
                [ZonePicker(Zones = [Zone.Head, Zone.Chest], ShowIf = "Espp")] public Zone Target = Zone.Head;
                [Toggle] public bool Esp;
            }
            """);
        Assert.Equal(["LUI001: ShowIf = \"Espp\", but S has no public field or property called Espp"], found);
    }

    [Theory]
    [InlineData("PublishAot")]
    [InlineData("PublishTrimmed")]
    public async Task Saved_graphs_check_nested_members_and_terminate_on_cycles(string property)
    {
        const string source = """
            public record Entry(Stack<int> History);
            public readonly record struct Value(int N);
            public class Node
            {
                public Node Next { get; set; }
                [System.Text.Json.Serialization.JsonIgnore] public Stack<int> Scratch = new();
            }
            public class Data
            {
                [Saved] public List<Entry> Entries = new();
                [Saved] public List<Value> Values = new();
                [Saved] public Node Root = new();
            }
            """;
        Assert.Empty(await Ids(source));
        var found = await Ids(source, property);
        Assert.Equal(2, found.Length);
        Assert.All(found, message => Assert.StartsWith("LUI008:", message));
    }
}
