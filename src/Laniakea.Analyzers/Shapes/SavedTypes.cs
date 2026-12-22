using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

// Only used for [Saved] and menu.Saved, which use the default JSON codec.
// Custom controls may supply their own representation.
internal static class SavedTypes
{
    internal static ITypeSymbol? Unsupported(ShapeContext context, ITypeSymbol root)
    {
        var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var pending = new Stack<ITypeSymbol>();
        pending.Push(root);
        while (pending.Count != 0)
        {
            var type = pending.Pop();
            if (!seen.Add(type) || type.TypeKind is TypeKind.TypeParameter or TypeKind.Error) continue;
            var kind = ShapeTypes.Kind(type);
            if (kind == ShapeTypes.Container.Unsupported) return type;
            if (type is IArrayTypeSymbol array)
            {
                pending.Push(array.ElementType);
                continue;
            }
            if (type is not INamedTypeSymbol named) continue;
            if (kind != ShapeTypes.Container.None)
            {
                foreach (var argument in named.TypeArguments) pending.Push(argument);
                continue;
            }

            // External assemblies can contribute their own registrations.
            if (!SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, context.Compilation.Assembly)) continue;
            if (named.TypeKind == TypeKind.Enum) continue;
            if (named.TypeKind == TypeKind.Struct || !context.CanName(named)) return named;
            if (!ShapeTypes.IsData(named)) continue;

            for (var owner = named; owner is not null && owner.SpecialType != SpecialType.System_Object; owner = owner.BaseType)
            {
                foreach (var member in owner.GetMembers())
                {
                    if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public) continue;
                    if (member.GetAttributes().Any(attr =>
                        attr.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonIgnoreAttribute"
                        && attr.NamedArguments.Length == 0)) continue;
                    if (member is IFieldSymbol field) pending.Push(field.Type);
                    if (member is IPropertySymbol { IsIndexer: false } property) pending.Push(property.Type);
                }
            }
        }
        return null;
    }
}
