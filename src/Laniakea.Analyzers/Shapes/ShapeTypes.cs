using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Laniakea.Analyzers.Shapes;

/// <summary>
/// What the generator works out about a class besides its members: its
/// constructors and class flags, the collections and nullables its members use
/// (registered so they need no MakeGenericType), and the plain data classes
/// they hold (shaped too, so saving them needs no reflection).
/// </summary>
internal sealed class ShapeTypes(ShapeContext laniakea)
{
    private const string Json = "System.Text.Json.Serialization";
    private const string Shapes = "global::Laniakea.Generated.LaniakeaShapes.";

    /// <summary>Collection registrations for the generated file, without duplicates.</summary>
    public SortedSet<string> Items { get; } = new(System.StringComparer.Ordinal);

    /// <summary>Data classes reached through members, to shape next.</summary>
    public List<INamedTypeSymbol> Found { get; } = [];

    /// <summary>The parameterless constructor as a lambda ("null" when there is none to call).</summary>
    public string Create(INamedTypeSymbol type, IReadOnlyList<INamedTypeSymbol> chain, MemberWriter writer)
    {
        var constructor = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0);
        if (type.IsAbstract || constructor is null || !laniakea.Reaches(constructor)) return "null";
        if (!HasRequired(chain)) return "static () => new " + type.ToDisplayString(AttributeCode.Full) + "()";
        // "new T()" doesn't compile while required members are unset; JSON sets them right after.
        return laniakea.HasUnsafeAccessor ? "static () => " + writer.Constructor(type, []) + "()" : "null";
    }

    /// <summary>1: a public parameterless constructor; 2: leave its JSON to System.Text.Json's reflection.</summary>
    public int Flags(INamedTypeSymbol type, IReadOnlyList<INamedTypeSymbol> chain, bool skippedPublic)
    {
        var constructor = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0);
        var flags = !type.IsAbstract && constructor?.DeclaredAccessibility == Accessibility.Public ? 1 : 0;
        if (skippedPublic || chain.Any(JsonByReflection) || (HasRequired(chain) && !laniakea.HasUnsafeAccessor)) flags |= 2;
        return flags;
    }

    /// <summary>
    /// For a class without a public parameterless constructor but exactly one public
    /// constructor with parameters (a positional record): the call that registers it,
    /// which System.Text.Json reads the class through. Null otherwise.
    /// </summary>
    public string? Constructor(INamedTypeSymbol type, IReadOnlyList<INamedTypeSymbol> chain, MemberWriter writer)
    {
        if (type.IsAbstract || (HasRequired(chain) && !laniakea.HasUnsafeAccessor)) return null;
        var visible = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).ToList();
        if (visible.Any(c => c.Parameters.Length == 0) || visible.Count != 1) return null;
        var constructor = visible[0];
        if (constructor.Parameters.Any(p => p.RefKind != RefKind.None || !laniakea.CanName(p.Type) || p.Type.IsRefLikeType)) return null;
        var defaults = new List<string>();
        foreach (var parameter in constructor.Parameters)
        {
            if (!parameter.HasExplicitDefaultValue) { defaults.Add("global::System.DBNull.Value"); continue; }
            if (Literal(parameter.ExplicitDefaultValue, parameter.Type) is not { } literal) return null;
            defaults.Add("(object)" + literal);
        }

        string Name(ITypeSymbol t) => t.ToDisplayString(AttributeCode.Full);
        var arguments = string.Join(", ", constructor.Parameters.Select((p, i) => $"({Name(p.Type)})a[{i}]"));
        var names = string.Join(", ", constructor.Parameters.Select(p => SymbolDisplay.FormatLiteral(p.Name, quote: true)));
        var types = string.Join(", ", constructor.Parameters.Select(p => $"typeof({Name(p.Type)})"));
        // With required members "new" doesn't compile until they are set; the constructor accessor skips that check.
        var call = HasRequired(chain) ? writer.Constructor(type, constructor.Parameters.Select(p => p.Type).ToList()) : "new " + Name(type);
        return $"{Shapes}Constructor(typeof({Name(type)}), static a => {call}({arguments}), new string[] {{ {names} }}, " +
            $"new global::System.Type[] {{ {types} }}, new object[] {{ {string.Join(", ", defaults)} }});";
    }

    // A parameter's default as C#, cast to its type; null when it can't be written.
    private static string? Literal(object? value, ITypeSymbol type)
    {
        var name = type.ToDisplayString(AttributeCode.Full);
        if (value is null) return type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T ? $"default({name})" : $"({name})null";
        return value switch
        {
            string text => SymbolDisplay.FormatLiteral(text, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool flag => flag ? "true" : "false",
            float f when float.IsNaN(f) || float.IsInfinity(f) => null,
            double d when double.IsNaN(d) || double.IsInfinity(d) => null,
            _ when value.GetType().IsPrimitive || value is decimal => $"({name})({SymbolDisplay.FormatPrimitive(value, quoteStrings: false, useHexadecimalNumbers: false)}{(value is decimal ? "m" : value is float ? "f" : "")})",
            _ => null,
        };
    }

    // System.Text.Json features the generated metadata doesn't copy: attributes other than
    // [JsonIgnore]/[JsonPropertyName] (on the class, a constructor or a member).
    private static bool JsonByReflection(INamedTypeSymbol type) =>
        type.GetAttributes().Any(IsJson)
        || type.InstanceConstructors.Any(c => c.GetAttributes().Any(IsJson))
        || type.GetMembers().Any(member => member.GetAttributes().Any(a => IsJson(a) && !IsKeptJson(a.AttributeClass)));

    private static bool HasRequired(IReadOnlyList<INamedTypeSymbol> chain) =>
        chain.Any(t => t.GetMembers().Any(m => m is IFieldSymbol { IsRequired: true } or IPropertySymbol { IsRequired: true }));

    private static bool IsJson(AttributeData attribute) => attribute.AttributeClass?.ContainingNamespace?.ToDisplayString() == Json;

    /// <summary>[JsonIgnore] and [JsonPropertyName]: written into the shape, the generated JSON honours them.</summary>
    public static bool IsKeptJson(INamedTypeSymbol? attribute) =>
        attribute?.ContainingNamespace?.ToDisplayString() == Json && attribute.Name is "JsonIgnoreAttribute" or "JsonPropertyNameAttribute";

    private static readonly string[] ItemKinds =
    [
        "System.Collections.Generic.List<T>", "System.Collections.Generic.HashSet<T>", "System.Collections.Generic.IList<T>",
        "System.Collections.Generic.ICollection<T>", "System.Collections.Generic.ISet<T>", "System.Collections.Generic.IEnumerable<T>",
        "System.Collections.Generic.IReadOnlyList<T>", "System.Collections.Generic.IReadOnlyCollection<T>",
    ];

    private static readonly string[] MapKinds =
    [
        "System.Collections.Generic.Dictionary<TKey, TValue>", "System.Collections.Generic.IDictionary<TKey, TValue>",
        "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>",
    ];

    /// <summary>Notes the collections, nullables and data classes in a member's type.</summary>
    public void Collect(ITypeSymbol type, int depth = 0)
    {
        if (depth > 6 || !laniakea.CanName(type)) return;
        string Name(ITypeSymbol t) => t.ToDisplayString(AttributeCode.Full);
        switch (type)
        {
            case IArrayTypeSymbol { Rank: 1 } array:
                Items.Add($"{Shapes}Items<{Name(array)}, {Name(array.ElementType)}>();");
                Collect(array.ElementType, depth + 1);
                return;
            case INamedTypeSymbol { IsGenericType: true } named:
                var definition = named.ConstructedFrom.ToDisplayString();
                if (System.Array.IndexOf(ItemKinds, definition) >= 0 || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                {
                    Items.Add($"{Shapes}Items<{Name(named)}, {Name(named.TypeArguments[0])}>();");
                    Collect(named.TypeArguments[0], depth + 1);
                }
                else if (System.Array.IndexOf(MapKinds, definition) >= 0)
                {
                    Items.Add($"{Shapes}Map<{Name(named.TypeArguments[0])}, {Name(named.TypeArguments[1])}>();");
                    Collect(named.TypeArguments[0], depth + 1);
                    Collect(named.TypeArguments[1], depth + 1);
                }

                return;
            case INamedTypeSymbol named when IsData(named):
                Found.Add(named);
                return;
        }
    }

    // A plain class (or record) of the app's, or a library's, that a saved member holds.
    private static bool IsData(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic || type.IsGenericType) return false;
        if (type.SpecialType != SpecialType.None) return false;
        var space = type.ContainingNamespace?.ToDisplayString() ?? "";
        if (space == "System" || space.StartsWith("System.") || space.StartsWith("Microsoft.")) return false;
        var visible = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).ToList();
        return type.InstanceConstructors.Any(c => c.Parameters.Length == 0) || visible.Count == 1;
    }
}
