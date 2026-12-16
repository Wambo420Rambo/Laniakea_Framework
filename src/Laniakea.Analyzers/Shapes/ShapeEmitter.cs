using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

/// <summary>The registration of one class, or null when the class is left to reflection.</summary>
internal static class ShapeEmitter
{
    public static string? Registration(ShapeContext laniakea, INamedTypeSymbol type, ShapeTypes types, MemberWriter writer, bool data)
    {
        if (type.IsGenericType || type.IsValueType) return null; // the class itself must be one closed type
        var chain = new List<INamedTypeSymbol>();
        for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            // A closed generic base (class S : Base<int>) is fine: its members are written with Base<int>.
            if (!laniakea.CanName(t) || t.IsValueType || t.IsUnboundGenericType) return null;
            chain.Insert(0, t);
        }

        var referenced = Referenced(chain);
        var members = new List<string>();
        var found = new List<ITypeSymbol>();
        var skippedPublic = false;
        foreach (var declaring in chain)
        {
            var ours = SymbolEqualityComparer.Default.Equals(declaring.ContainingAssembly, laniakea.Compilation.Assembly);
            foreach (var member in declaring.GetMembers())
            {
                if (member.IsImplicitlyDeclared) continue;
                if (member.GetAttributes().Any(a => a.AttributeClass?.Name == "CompilerGeneratedAttribute")) continue;
                var hasLaniakea = member.GetAttributes().Any(a => ShapeContext.IsLaniakeaAttribute(a.AttributeClass));
                // Metadata includes protected members. Include callbacks and annotated members
                // the menu uses, but not unrelated implementation details of dependency types.
                if (!ours && member.DeclaredAccessibility != Accessibility.Public
                    && !hasLaniakea && !referenced.Contains(member.Name)) continue;
                var attributes = AttributeCode.All(laniakea, member);
                if (attributes is null) return null;
                var code = member switch
                {
                    IFieldSymbol { IsConst: false } field => writer.Field(declaring, field, attributes),
                    IPropertySymbol { IsIndexer: false } property => writer.Property(declaring, property, attributes),
                    IMethodSymbol { MethodKind: MethodKind.Ordinary, IsGenericMethod: false } method => writer.Method(declaring, method, attributes),
                    _ => MemberWriter.Skip,
                };
                if (code is null) return null;            // a member the menu needs that can't be written
                var json = member is IFieldSymbol or IPropertySymbol && !member.IsStatic && member.DeclaredAccessibility == Accessibility.Public;
                if (code == MemberWriter.Skip)
                {
                    // Skipped, but named by OnChange/ShowIf/ItemsFrom...: reflection would have found it, so let it.
                    if (hasLaniakea || referenced.Contains(member.Name)) return null;
                    skippedPublic |= json;
                    continue;
                }

                members.Add(code);
                if (member is IPropertySymbol selectedProperty && !data)
                    members.AddRange(SelectorAliases.Emit(laniakea, type, chain, selectedProperty));
                if ((data && json) || (hasLaniakea && member is IFieldSymbol or IPropertySymbol))
                    found.Add(member is IFieldSymbol f ? f.Type : ((IPropertySymbol)member).Type);
            }
        }

        foreach (var memberType in found) types.Collect(memberType);
        var name = type.ToDisplayString(AttributeCode.Full);
        var text = new StringBuilder();
        text.AppendLine($"global::Laniakea.Generated.LaniakeaShapes.Add<{name}>({types.Flags(type, chain, skippedPublic)}, {types.Create(type, chain, writer)},");
        text.AppendLine("                static () => new global::Laniakea.Generated.ShapeMember[]");
        text.AppendLine("                {");
        foreach (var member in members) text.AppendLine("                    " + member + ",");
        text.Append("                });");
        if (types.Constructor(type, chain, writer) is { } constructor) text.AppendLine().Append("            " + constructor);
        return text.ToString();
    }

    // Only attributes that refer to members of this settings hierarchy. Labels and page titles do not.
    private static HashSet<string> Referenced(List<INamedTypeSymbol> chain)
    {
        var names = new HashSet<string>();
        foreach (var attribute in chain.SelectMany(t => t.GetMembers()).SelectMany(m => m.GetAttributes()))
        {
            if (!ShapeContext.IsLaniakeaAttribute(attribute.AttributeClass)) continue;
            foreach (var argument in attribute.NamedArguments)
            {
                if (argument.Value is not { Kind: TypedConstantKind.Primitive, Value: string text }) continue;
                var name = argument.Key switch
                {
                    "ShowIf" or "EnableIf" => text.Trim().TrimStart('!').Trim(),
                    "OnChange" or "OptionsOf" or "ItemsFrom" => text.Trim(),
                    _ => "",
                };
                if (name.Length > 0) names.Add(name);
            }
        }

        return names;
    }
}
