using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers;

/// <summary>One check per attribute property: null when the name is fine, else the rule and its message arguments.</summary>
internal static class Names
{
    public static (DiagnosticDescriptor Rule, object[] Arguments)? Condition(INamedTypeSymbol owner, string spec, string property)
    {
        var name = spec.Trim().TrimStart('!').Trim();
        var member = PublicInstance(owner, name).FirstOrDefault();
        if (member is null)
            return (Rules.Condition, [property, spec, $"{owner.Name} has no public field or property called {name}"]);
        var type = TypeOf(member);
        if (type?.SpecialType != SpecialType.System_Boolean || (member is IPropertySymbol { GetMethod: null }))
            return (Rules.Condition, [property, spec, $"{owner.Name}.{name} isn't a bool (it is {type?.ToDisplayString() ?? "not readable"})"]);
        return null;
    }

    public static (DiagnosticDescriptor Rule, object[] Arguments)? OnChange(INamedTypeSymbol owner, string name, ITypeSymbol? valueType, LaniakeaTypes types)
    {
        var fits = All(owner).OfType<IMethodSymbol>().Any(method =>
            method.Name == name && !method.IsStatic && Callable(method)
            && (method.Parameters.Length == 0
                || (method.Parameters.Length == 1 && valueType is not null && types.Fits(valueType, method.Parameters[0].Type))));
        return fits ? null : (Rules.OnChange, [name, owner.Name, valueType?.ToDisplayString() ?? "object"]);
    }

    // The generator and diagnostics must agree about which methods can receive
    // an ordinary argument and return a value through the generated delegate.
    internal static bool Callable(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Ordinary && !method.IsGenericMethod
        && !method.ReturnsByRef && !method.ReturnsByRefReadonly
        && !Unsupported(method.ReturnType) && method.Parameters.Length <= 1
        && method.Parameters.All(p => p.RefKind == RefKind.None && !Unsupported(p.Type));

    private static bool Unsupported(ITypeSymbol type) =>
        type.IsRefLikeType || type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer;

    public static (DiagnosticDescriptor Rule, object[] Arguments)? OptionsOf(INamedTypeSymbol owner, string name, LaniakeaTypes types)
    {
        var row = All(owner).Any(member => member.Name == name && member is IFieldSymbol or IPropertySymbol or IMethodSymbol
            && member.GetAttributes().Any(attribute => types.IsControl(attribute.AttributeClass)));
        return row ? null : (Rules.OptionsOf, [name, owner.Name]);
    }

    public static (DiagnosticDescriptor Rule, object[] Arguments)? ItemsFrom(INamedTypeSymbol owner, string name, LaniakeaTypes types)
    {
        if (types.Strings is null) return null;
        var gives = All(owner).Any(member => member.Name == name && member switch
        {
            IPropertySymbol property => property.GetMethod is not null && types.Fits(property.Type, types.Strings),
            IFieldSymbol field => types.Fits(field.Type, types.Strings),
            IMethodSymbol method => Callable(method) && method.Parameters.Length == 0 && types.Fits(method.ReturnType, types.Strings),
            _ => false,
        });
        return gives ? null : (Rules.ItemsFrom, [name, owner.Name]);
    }

    public static (DiagnosticDescriptor Rule, object[] Arguments)? TitleFrom(AttributeData listOf, string name)
    {
        if (listOf.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol item) return null;
        // The title is read for every item: a write-only property fails on the first one.
        var found = PublicInstance(item, name).Any(member => TypeOf(member)?.SpecialType == SpecialType.System_String &&
            member is IFieldSymbol or IPropertySymbol { GetMethod: not null });
        return found ? null : (Rules.TitleFrom, [name, item.Name]);
    }

    private static IEnumerable<ISymbol> PublicInstance(INamedTypeSymbol type, string name) =>
        All(type).Where(member => member.Name == name && !member.IsStatic && member.DeclaredAccessibility == Accessibility.Public
            && member is IFieldSymbol or IPropertySymbol);

    // The type's own members and those of its base classes.
    private static IEnumerable<ISymbol> All(INamedTypeSymbol type)
    {
        for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
            foreach (var member in t.GetMembers())
                yield return member;
    }

    private static ITypeSymbol? TypeOf(ISymbol member) => member switch
    {
        IFieldSymbol field => field.Type,
        IPropertySymbol property => property.Type,
        _ => null,
    };
}
