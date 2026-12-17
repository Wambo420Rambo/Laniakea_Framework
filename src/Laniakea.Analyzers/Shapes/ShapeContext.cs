using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

/// <summary>What the generator asks about types: Laniakea UI's attributes, reachability.</summary>
internal sealed class ShapeContext(Compilation compilation)
{
    private static readonly string[] Starters = ["PageAttribute", "TabAttribute", "SectionAttribute", "SeparatorAttribute", "ControlAttribute"];

    // One context per compilation (null: Laniakea UI isn't referenced), shared by every class the
    // generator looks at, so its lookups and the answers below are made once, not once per class.
    private static readonly ConditionalWeakTable<Compilation, Holder> Contexts = new();

    private sealed class Holder(ShapeContext? context)
    {
        public ShapeContext? Context { get; } = context;
    }

    /// <summary>The context for <paramref name="compilation"/>, or null when it doesn't use Laniakea UI.</summary>
    public static ShapeContext? For(Compilation compilation) =>
        Contexts.GetValue(compilation, static c => new Holder(
            c.GetTypeByMetadataName("Laniakea.Generated.LaniakeaShapes") is null ? null : new ShapeContext(c))).Context;

    public Compilation Compilation { get; } = compilation;

    public bool HasUnsafeAccessor { get; } =
        compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.UnsafeAccessorAttribute") is not null;

    // Per class (a base class is asked again for every class deriving from it): whose members start rows.
    private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _declaresRows = new(SymbolEqualityComparer.Default);

    // Per attribute class: whether it is (or derives from) one that starts rows.
    private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _starters = new(SymbolEqualityComparer.Default);

    /// <summary>A class whose members (or a base class's) carry a Page, Tab, Section, Separator or control attribute.</summary>
    public bool IsSettingsClass(INamedTypeSymbol type)
    {
        // An abstract base is not a menu root, but its own assembly can still
        // supply descriptors for private callbacks used by a derived settings class.
        if (type.TypeKind != TypeKind.Class || type.IsStatic) return false;
        for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
            if (_declaresRows.GetOrAdd(t, DeclaresRows)) return true;
        return false;
    }

    private bool DeclaresRows(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
            foreach (var attribute in member.GetAttributes())
                if (attribute.AttributeClass is { } kind && _starters.GetOrAdd(kind, StartsRows)) return true;
        return false;
    }

    private static bool StartsRows(INamedTypeSymbol attribute)
    {
        for (var t = attribute; t is not null; t = t.BaseType)
            if (System.Array.IndexOf(Starters, t.Name) >= 0 && IsLaniakea(t)) return true;
        return false;
    }

    /// <summary>An attribute the menu may ask for: declared in Laniakea UI, or derived from a Laniakea UI attribute (custom controls).</summary>
    public static bool IsLaniakeaAttribute(INamedTypeSymbol? attribute)
    {
        for (var t = attribute; t is not null; t = t.BaseType)
            if (IsLaniakea(t)) return true;
        return false;
    }

    private static bool IsLaniakea(INamedTypeSymbol type) =>
        type.ContainingNamespace is { Name: "Laniakea", ContainingNamespace.IsGlobalNamespace: true } && IsLaniakeaAssembly(type.ContainingAssembly);

    // Per assembly symbol: the lookup below walks its types, so it is made once.
    private static readonly ConditionalWeakTable<IAssemblySymbol, object> LaniakeaAssemblies = new();
    private static readonly object Yes = new(), No = new();

    /// <summary>
    /// The menu library itself, found by a type only it defines, not by its file name:
    /// a build with another <c>LaniakeaMenuAssemblyName</c> still gets its shapes.
    /// </summary>
    public static bool IsLaniakeaAssembly(IAssemblySymbol? assembly) =>
        assembly is not null && LaniakeaAssemblies.GetValue(assembly,
            static a => a.GetTypeByMetadataName("Laniakea.Generated.LaniakeaShapes") is null ? No : Yes) == Yes;

    /// <summary>True when generated code in this assembly can name the type (public, or internal here, all the way out).</summary>
    public bool CanName(ITypeSymbol type, bool typeOf = false)
    {
        switch (type)
        {
            case IArrayTypeSymbol array: return CanName(array.ElementType, typeOf);
            case IPointerTypeSymbol or IFunctionPointerTypeSymbol or ITypeParameterSymbol or IDynamicTypeSymbol: return false;
            case INamedTypeSymbol named when named.TypeKind != TypeKind.Error:
                for (var t = named; t is not null; t = t.ContainingType)
                {
                    if (t.IsFileLocal || !Reaches(t)) return false;
                    // typeof(Dictionary<,>) is legal without referencing its type
                    // parameters; constructors and member bindings use closed types.
                    if (typeOf && t.IsUnboundGenericType) continue;
                    foreach (var argument in t.TypeArguments)
                        if (!CanName(argument, typeOf)) return false;
                }
                return true;
            default: return false;
        }
    }

    /// <summary>True when this assembly can use the member directly (else an UnsafeAccessor).</summary>
    public bool Reaches(ISymbol symbol) => symbol.DeclaredAccessibility switch
    {
        Accessibility.Public => true,
        Accessibility.Internal or Accessibility.ProtectedOrInternal =>
            SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, Compilation.Assembly),
        _ => false,
    };
}
