using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

/// <summary>What the generator asks about types: Laniakea UI's attributes, reachability.</summary>
internal sealed class ShapeContext(Compilation compilation)
{
    private static readonly string[] Starters = ["PageAttribute", "TabAttribute", "SectionAttribute", "SeparatorAttribute", "ControlAttribute"];

    public Compilation Compilation { get; } = compilation;

    public bool HasUnsafeAccessor { get; } =
        compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.UnsafeAccessorAttribute") is not null;

    /// <summary>A class whose members (or a base class's) carry a Page, Tab, Section, Separator or control attribute.</summary>
    public bool IsSettingsClass(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.IsStatic || type.IsAbstract) return false;
        for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
            foreach (var member in t.GetMembers())
                foreach (var attribute in member.GetAttributes())
                    if (StartsRows(attribute.AttributeClass)) return true;
        return false;
    }

    private static bool StartsRows(INamedTypeSymbol? attribute)
    {
        for (var t = attribute; t is not null; t = t.BaseType)
            if (IsLaniakea(t) && System.Array.IndexOf(Starters, t.Name) >= 0) return true;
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
        type.ContainingNamespace?.ToDisplayString() is "Laniakea" && IsLaniakeaAssembly(type.ContainingAssembly);

    /// <summary>
    /// The menu library itself, found by a type only it defines, not by its file name:
    /// a build with another <c>LaniakeaMenuAssemblyName</c> still gets its shapes.
    /// </summary>
    public static bool IsLaniakeaAssembly(IAssemblySymbol? assembly) =>
        assembly?.GetTypeByMetadataName("Laniakea.Generated.LaniakeaShapes") is not null;

    /// <summary>True when generated code in this assembly can name the type (public, or internal here, all the way out).</summary>
    public bool CanName(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array: return CanName(array.ElementType);
            case IPointerTypeSymbol or IFunctionPointerTypeSymbol or ITypeParameterSymbol or IDynamicTypeSymbol: return false;
            case INamedTypeSymbol named:
                if (named.IsFileLocal) return false;
                foreach (var argument in named.TypeArguments)
                    if (!CanName(argument)) return false;
                for (var t = named; t is not null; t = t.ContainingType)
                    if (!Reaches(t)) return false;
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
