using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

// C#'s bound interface implementation and virtual override slot are already
// known to the compiler. Record them as type identities, so evaluating Watch
// need not ask Native AOT for a reflection interface map (not supported there).
internal static class SelectorAliases
{
    public static IEnumerable<string> Emit(ShapeContext context, INamedTypeSymbol root,
        IReadOnlyList<INamedTypeSymbol> chain, IPropertySymbol property)
    {
        if (property.IsStatic || property.GetMethod is null) yield break;
        var slot = Slot(property);
        var emitted = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default) { property.ContainingType };
        foreach (var owner in chain)
        {
            if (owner.GetMembers(property.Name).OfType<IPropertySymbol>().Any(candidate =>
                candidate.GetMethod is not null && SymbolEqualityComparer.Default.Equals(Slot(candidate), slot))
                && emitted.Add(owner))
                yield return Descriptor(property, owner);
        }
        foreach (var contract in root.AllInterfaces)
        {
            if (!context.CanName(contract)) continue;
            foreach (var entry in contract.GetMembers(property.Name).OfType<IPropertySymbol>())
                if (entry.GetMethod is not null && root.FindImplementationForInterfaceMember(entry) is IPropertySymbol implementation
                    && SymbolEqualityComparer.Default.Equals(Slot(implementation), slot) && emitted.Add(contract))
                    yield return Descriptor(property, contract);
        }
    }

    private static IPropertySymbol Slot(IPropertySymbol property)
    {
        while (property.OverriddenProperty is { } @base) property = @base;
        return property;
    }

    // Bit 64 in ShapeMember.Other is a selector alias for the preceding property.
    private static string Descriptor(IPropertySymbol property, INamedTypeSymbol alias) =>
        $"global::Laniakea.Generated.ShapeMember.Other<{property.ContainingType.ToDisplayString(AttributeCode.Full)}>(" +
        Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(property.Name, quote: true) +
        $", 64, global::System.Array.Empty<global::System.Attribute>(), typeof({alias.ToDisplayString(AttributeCode.Full)}), global::System.Type.EmptyTypes)";
}
