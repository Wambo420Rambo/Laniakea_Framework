using System.Reflection;
using System.Text.Json.Serialization;
using Laniakea.Model;

namespace Laniakea.Tests;

/// <summary>The source generator's shapes: every reachable settings class has one, and it matches reflection.</summary>
public class ShapeGeneratorTests
{
    // Settings classes in this assembly: a member with a Page/Tab/Section/Separator or control attribute.
    // (A class whose attribute throws when created is left out: reflection can't read it either.)
    private static IEnumerable<Type> SettingsClasses() => typeof(ShapeGeneratorTests).Assembly.GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && HasRows(type));

    private static bool HasRows(Type type)
    {
        try
        {
            return type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                .Any(member => member.GetCustomAttributes().Any(a => a is PageAttribute or TabAttribute or SectionAttribute or SeparatorAttribute or ControlAttribute));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Types generated code can't name (private nested classes): left to reflection on purpose.
    private static bool Nameable(Type type)
    {
        for (var t = type; t is not null; t = t.DeclaringType)
            if (!(t.IsPublic || t.IsNestedPublic || t.IsNotPublic || t.IsNestedAssembly)) return false;
        return true;
    }

    [Fact]
    public void Every_nameable_settings_class_has_a_generated_shape()
    {
        var missing = SettingsClasses().Where(Nameable).Where(type => !Shapes.IsGenerated(type)).Select(type => type.FullName).ToList();
        Assert.True(missing.Count == 0, "No generated shape:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Generated_shapes_match_reflection()
    {
        var problems = new List<string>();
        foreach (var type in SettingsClasses().Where(Shapes.IsGenerated))
        {
            var generated = Shapes.Of(type);
            var reflected = Shapes.ReflectedOf(type)
                .Where(m => !(m is { Kind: MemberKind.Field, IsStatic: true } && IsConst(type, m.Name)))
                .Where(m => m.DeclaringType.Assembly == type.Assembly || m.IsPublic)
                .ToList();
            foreach (var r in reflected)
            {
                var g = generated.FirstOrDefault(m => m.Name == r.Name && m.Kind == r.Kind && m.DeclaringType == r.DeclaringType
                    && m.Parameters.SequenceEqual(r.Parameters));
                var where = $"{type.Name}.{r.Name}";
                if (g is null)
                {
                    if (r.Attributes.Any(IsLaniakea)) problems.Add(where + ": missing");
                    continue;
                }

                if (g.ValueType != r.ValueType) problems.Add($"{where}: type {g.ValueType} vs {r.ValueType}");
                if ((g.IsPublic, g.IsStatic, g.IsInitOnly) != (r.IsPublic, r.IsStatic, r.IsInitOnly)) problems.Add(where + ": flags");
                if (r.Kind != MemberKind.Method && (g.CanRead, g.CanWrite) != (r.CanRead, r.CanWrite) && r.Attributes.Any(IsLaniakea))
                    problems.Add(where + ": read/write");
                var want = r.Attributes.Where(a => IsLaniakea(a) || a is JsonIgnoreAttribute or JsonPropertyNameAttribute).Select(Describe).ToList();
                var got = g.Attributes.Select(Describe).ToList();
                if (!want.SequenceEqual(got)) problems.Add($"{where}: attributes\n  {string.Join(" ", got)}\n  {string.Join(" ", want)}");
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    private static bool IsConst(Type type, string name) =>
        type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy) is { IsLiteral: true };

    private static bool IsLaniakea(Attribute attribute)
    {
        for (var t = attribute.GetType(); t is not null; t = t.BaseType)
            if (t.Namespace == "Laniakea" && t.Assembly == typeof(LaniakeaMenu).Assembly) return true;
        return false;
    }

    // An attribute as its type and every public property value.
    private static string Describe(Attribute attribute) => attribute.GetType().Name + "(" + string.Join(", ", attribute.GetType()
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "TypeId")
        .OrderBy(p => p.Name)
        .Select(p => p.Name + "=" + Text(p.GetValue(attribute)))) + ")";

    private static string Text(object? value) => value switch
    {
        null => "null",
        string text => text,
        System.Collections.IEnumerable items => "[" + string.Join(",", items.Cast<object?>().Select(Text)) + "]",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "",
    };

    [Fact]
    public void Generated_accessors_read_write_and_call_like_reflection()
    {
        var settings = new Settings();
        var fov = Shapes.Of(typeof(Settings)).Single(m => m.Name == nameof(Settings.Fov));
        Assert.IsNotType<ReflectedMember>(fov);
        fov.SetValue(settings, 12f);
        Assert.Equal(12f, settings.Fov);
        fov.Setter<float>()(settings, 30f);
        Assert.Equal(30f, fov.Getter<float>()(settings));
        Assert.Equal(30f, fov.GetValue(settings));

        var hidden = Shapes.Of(typeof(Settings)).Single(m => m.Name == "_hidden");
        hidden.SetValue(settings, 5);
        Assert.Equal(5, settings.Hidden);
        Shapes.Of(typeof(Settings)).Single(m => m.Name == "Bump").Call(settings);
        Shapes.Of(typeof(Settings)).Single(m => m.Name == "Changed" && m.Parameters.Count == 1).Call(settings, 7f);
        Assert.Equal((6, 7f), (settings.Hidden, settings.Last));
        var oops = Shapes.Of(typeof(Settings)).Single(m => m.Name == "Throws");
        Assert.Throws<FormatException>(() => oops.Call(settings));
    }

    // A closed generic base class and init-only setters are generated too (they used to force reflection).
    // (An init setter with a Laniakea UI attribute inside a generic base still needs reflection: no accessor reaches it.)
    public class GenericBase<T>
    {
        [Slider(0, 10)] public float Level = 2;
        public T? Extra;
        [Toggle] public bool Shared { get; set; }
        private int _secret = 1;
        public int Secret => _secret;
    }

    public sealed class FromGeneric : GenericBase<int>
    {
        [Toggle] public bool Own;
    }

    public sealed class InitSettings
    {
        [Toggle] public bool Flag { get; init; } = true;
        public required int Needed { get; set; }
    }

    [Fact]
    public void A_generic_base_class_and_init_setters_are_generated()
    {
        Assert.True(Shapes.IsGenerated(typeof(FromGeneric)));
        Assert.True(Shapes.IsGenerated(typeof(InitSettings)));
        var level = Shapes.Of(typeof(FromGeneric)).Single(m => m.Name == "Level");
        Assert.Equal(typeof(GenericBase<int>), level.DeclaringType);
        var settings = new FromGeneric();
        level.SetValue(settings, 7f);
        Shapes.Of(typeof(FromGeneric)).Single(m => m.Name == "Shared").SetValue(settings, true);
        Assert.Equal((7f, true), (settings.Level, settings.Shared));

        var init = (InitSettings)Shapes.Create(typeof(InitSettings)); // required members: made without "new"
        Shapes.Of(typeof(InitSettings)).Single(m => m.Name == "Flag").SetValue(init, false);
        Assert.False(init.Flag);
        Assert.Equal(["Flag"], MenuModel.Build(init).AllRows.Select(row => row.Member!.Name));
    }

    // An attribute that throws in its constructor is a normal start-up error, not a crash when the assembly loads.
    public sealed class ExplodingAttribute : ControlAttribute
    {
        public ExplodingAttribute([System.Runtime.CompilerServices.CallerLineNumber] int line = 0, [System.Runtime.CompilerServices.CallerFilePath] string file = "")
            : base(line, file) => throw new FormatException("bad attribute");

        public override Control CreateControl(Type valueType) => throw new NotSupportedException();
    }

    public sealed class Exploding
    {
        [Exploding] public bool X;
    }

    [Fact]
    public void An_attribute_that_throws_fails_when_the_menu_is_built_and_names_the_class()
    {
        Assert.True(Shapes.IsGenerated(typeof(Exploding))); // registered at load without running the attribute
        var error = Assert.Throws<InvalidOperationException>(() => Shapes.Of(typeof(Exploding)));
        Assert.Contains("Exploding", error.Message);
        Assert.Contains("bad attribute", error.Message);
    }

    [Theory]
    [InlineData("protected", false, false)]
    [InlineData("private", true, false)]
    [InlineData("private", false, false)]
    [InlineData("private", true, true)]
    public void A_hook_in_a_referenced_base_is_available_to_the_generated_model(string visibility, bool generateBase, bool abstractBase)
    {
        // Emit the base as real metadata, just like a referenced NuGet or project assembly.
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => Microsoft.CodeAnalysis.MetadataReference.CreateFromFile(path)).ToArray();
        const string prelude = "using Laniakea;\n";
        var token = TestContext.Current.CancellationToken;
        var options = new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary);
        var modifier = abstractBase ? "abstract " : "";
        var library = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("ExternalShapeBase",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(prelude + $$"""
                public class ExternalSettingsAncestor
                {
                    public int Calls;
                    public void Refresh(bool _) => Calls += 10;
                }
                public {{modifier}}class ExternalSettingsBase : ExternalSettingsAncestor
                {
                    [Toggle(OnChange = nameof(Refresh))] public bool On;
                    {{visibility}} new void Refresh(bool _) => Calls++;
                }
                """, cancellationToken: token)], refs, options);
        if (generateBase)
        {
            var baseGenerator = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver.Create(new Analyzers.Shapes.ShapeGenerator());
            _ = baseGenerator.RunGeneratorsAndUpdateCompilation(library, out var updated, out var baseDiagnostics, token);
            Assert.Empty(baseDiagnostics);
            library = (Microsoft.CodeAnalysis.CSharp.CSharpCompilation)updated;
        }
        using var baseBytes = new MemoryStream();
        var emittedBase = library.Emit(baseBytes, cancellationToken: token);
        Assert.True(emittedBase.Success, string.Join("\n", emittedBase.Diagnostics));
        var client = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("ExternalShapeConsumer",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("public class ExternalDerivedSettings : ExternalSettingsBase {}", cancellationToken: token)],
            refs.Append(Microsoft.CodeAnalysis.MetadataReference.CreateFromImage(baseBytes.ToArray())), options);
        var generator = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver.Create(new Analyzers.Shapes.ShapeGenerator());
        _ = generator.RunGeneratorsAndUpdateCompilation(client, out var output, out var diagnostics, token);
        Assert.Empty(diagnostics);
        using var clientBytes = new MemoryStream();
        var emittedClient = output.Emit(clientBytes, cancellationToken: token);
        Assert.True(emittedClient.Success, string.Join("\n", emittedClient.Diagnostics));

        var context = new System.Runtime.Loader.AssemblyLoadContext(null, isCollectible: true);
        context.Resolving += (_, name) => AssemblyLoadContextDefault(name);
        baseBytes.Position = 0;
        clientBytes.Position = 0;
        _ = context.LoadFromStream(baseBytes);
        var assembly = context.LoadFromStream(clientBytes);
        var type = assembly.GetType("ExternalDerivedSettings", throwOnError: true)!;
        var settings = Activator.CreateInstance(type)!;
        Assert.True(Shapes.IsGenerated(type));
        var row = Assert.Single(MenuModel.Build(settings).AllRows);
        Assert.NotNull(row.OnChange);
        row.OnChange(true);
        Assert.Equal(1, type.GetField("Calls")!.GetValue(settings));
        if (generateBase)
        {
            Assert.True(Shapes.IsGenerated(type.BaseType!));
            Assert.DoesNotContain(type.BaseType!, Shapes.ReflectedTypes);
        }

        static Assembly? AssemblyLoadContextDefault(AssemblyName name) =>
            System.Runtime.Loader.AssemblyLoadContext.Default.Assemblies.FirstOrDefault(a => AssemblyName.ReferenceMatchesDefinition(a.GetName(), name));
    }
    public sealed class GeneratedRefCallback
    {
        [Toggle(OnChange = nameof(Refresh))] public bool On;
        private void Refresh(ref bool _) { }
    }

    private sealed class ReflectedRefCallback
    {
        [Toggle(OnChange = nameof(Refresh))] public bool On;
        private void Refresh(ref bool _) { }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_by_ref_callback_is_rejected_when_the_menu_is_built(bool generated)
    {
        var settings = generated ? (object)new GeneratedRefCallback() : new ReflectedRefCallback();
        Assert.Equal(generated, Shapes.IsGenerated(settings.GetType()));
        var error = Assert.Throws<InvalidOperationException>(() => MenuModel.Build(settings));
        Assert.Contains("OnChange", error.Message);
        Assert.Contains("Refresh", error.Message);
    }

    public sealed class LabelIsNotAMemberReference
    {
        public const string VisualLabel = "constant";
        [Toggle(Label = nameof(VisualLabel))] public bool On;
    }

    [Fact]
    public void A_label_matching_an_omitted_member_still_generates_the_shape() =>
        Assert.True(Shapes.IsGenerated(typeof(LabelIsNotAMemberReference)));
    public sealed class Settings
    {
        [Slider(0, 180)] public float Fov = 90;
        private int _hidden;
        public int Hidden => _hidden;
        public float Last;
        [Button] public void Bump() => _hidden++;
        private void Changed(float value) => Last = value;
        [Button] public void Throws() => throw new FormatException("boom");
    }
}
