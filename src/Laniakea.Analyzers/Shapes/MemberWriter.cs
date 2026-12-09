using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers.Shapes;

/// <summary>
/// One member as a <c>ShapeMember</c> factory call. Members this assembly can't
/// reach directly go through an <c>[UnsafeAccessor]</c> (no reflection either).
/// Returns <see cref="Skip"/> for a member the menu never uses, null when the class can't be generated.
/// </summary>
internal sealed class MemberWriter(ShapeContext laniakea, StringBuilder accessors)
{
    public const string Skip = "\0";
    private const string Factory = "global::Laniakea.Generated.ShapeMember.";
    private const string Accessor = "global::System.Runtime.CompilerServices.UnsafeAccessor";
    private int _next;

    public string? Field(INamedTypeSymbol declaring, IFieldSymbol field, string attributes)
    {
        if (!Usable(field.Type)) return Skip;
        string owner = Name(declaring), type = Name(field.Type), get, set;
        if (laniakea.Reaches(field))
        {
            var target = field.IsStatic ? owner : "o";
            get = $"static o => {target}.{Id(field.Name)}";
            set = field.IsReadOnly ? "null" : $"static (o, v) => {target}.{Id(field.Name)} = v";
        }
        else
        {
            if (!laniakea.HasUnsafeAccessor) return null;
            if (declaring.IsGenericType) return Skip; // no UnsafeAccessor into a generic base; skipped (the class bails if the menu needs it)
            var name = Declare(field.IsStatic ? "StaticField" : "Field", field.Name, "ref " + type, owner);
            get = $"static o => {name}(o)";
            set = field.IsReadOnly ? "null" : $"static (o, v) => {name}(o) = v";
        }

        var flags = int.Parse(Flags(field.DeclaredAccessibility, field.IsStatic, field.IsReadOnly)) | (field.IsRequired ? 32 : 0);
        return $"{Factory}Value<{owner}, {type}>({Literal(field.Name)}, true, {flags}, {attributes}, {get}, {set})";
    }

    public string? Property(INamedTypeSymbol declaring, IPropertySymbol property, string attributes)
    {
        if (property.ExplicitInterfaceImplementations.Length > 0 || property.ReturnsByRef || property.ReturnsByRefReadonly || !Usable(property.Type)) return Skip;
        string owner = Name(declaring), type = Name(property.Type);
        var target = property.IsStatic ? owner : "o";
        string get = "null", set = "null";
        if (property.GetMethod is { } getter)
        {
            if (laniakea.Reaches(getter)) get = $"static o => {target}.{Id(property.Name)}";
            else if (!laniakea.HasUnsafeAccessor) return null;
            else if (declaring.IsGenericType) return Skip;
            else get = $"static o => {Declare(property.IsStatic ? "StaticMethod" : "Method", "get_" + property.Name, type, owner)}(o)";
        }

        if (property.SetMethod is { } setter)
        {
            // An init setter can't be assigned outside an initializer; the accessor method still works (as reflection did).
            if (laniakea.Reaches(setter) && !setter.IsInitOnly) set = $"static (o, v) => {target}.{Id(property.Name)} = v";
            else if (!laniakea.HasUnsafeAccessor || declaring.IsGenericType)
            {
                if (property.GetAttributes().Any(a => ShapeContext.IsLaniakeaAttribute(a.AttributeClass))) return null;
            }
            else set = $"static (o, v) => {Declare(property.IsStatic ? "StaticMethod" : "Method", "set_" + property.Name, "void", owner, type)}(o, v)";
        }

        var visible = Wider(property.GetMethod?.DeclaredAccessibility, property.SetMethod?.DeclaredAccessibility);
        var flags = int.Parse(Flags(visible, property.IsStatic, false))
            | (Public(property, property.GetMethod) ? 8 : 0) | (Public(property, property.SetMethod) && set != "null" ? 16 : 0)
            | (property.IsRequired ? 32 : 0);
        return $"{Factory}Value<{owner}, {type}>({Literal(property.Name)}, false, {flags}, {attributes}, {get}, {set})";
    }

    public string? Method(INamedTypeSymbol declaring, IMethodSymbol method, string attributes)
    {
        if (method.ExplicitInterfaceImplementations.Length > 0 || method.ReturnsByRef || method.ReturnsByRefReadonly) return Skip;
        if (method.Parameters.Any(p => !Usable(p.Type)) || (!method.ReturnsVoid && !laniakea.CanName(method.ReturnType))) return Skip;
        string owner = Name(declaring), returns = method.ReturnsVoid ? "void" : Name(method.ReturnType);
        var flags = Flags(method.DeclaredAccessibility, method.IsStatic, false);
        var callable = method.Parameters.Length <= 1 && method.Parameters.All(p => p.RefKind == RefKind.None) && !method.ReturnType.IsRefLikeType;
        if (!callable)
        {
            var types = string.Join(", ", method.Parameters.Select(p => $"typeof({Name(p.Type)})"));
            return $"{Factory}Other<{owner}>({Literal(method.Name)}, {flags}, {attributes}, typeof({returns}), new global::System.Type[] {{ {types} }})";
        }

        var parameter = method.Parameters.Length == 1 ? Name(method.Parameters[0].Type) : null;
        string call;
        if (laniakea.Reaches(method))
            call = (method.IsStatic ? owner : "o") + "." + Id(method.Name) + (parameter is null ? "()" : "(a)");
        else if (!laniakea.HasUnsafeAccessor) return null;
        else if (declaring.IsGenericType) return Skip;
        else call = Declare(method.IsStatic ? "StaticMethod" : "Method", method.Name, returns, owner, parameter) + (parameter is null ? "(o)" : "(o, a)");

        var body = method.ReturnsVoid ? $"{{ {call}; return null; }}" : call;
        return parameter is null
            ? $"{Factory}Method<{owner}>({Literal(method.Name)}, {flags}, {attributes}, typeof({returns}), static o => {body})"
            : $"{Factory}Method<{owner}, {parameter}>({Literal(method.Name)}, {flags}, {attributes}, typeof({returns}), static (o, a) => {body})";
    }

    /// <summary>An [UnsafeAccessor] for the parameterless constructor (it skips the required-members check); its name.</summary>
    public string Constructor(INamedTypeSymbol type, System.Collections.Generic.IReadOnlyList<ITypeSymbol> parameters)
    {
        var name = "Access" + _next++;
        var list = string.Join(", ", parameters.Select((p, i) => Name(p) + " p" + i));
        accessors.AppendLine($"        [{Accessor}(global::System.Runtime.CompilerServices.UnsafeAccessorKind.Constructor)]");
        accessors.AppendLine($"        private static extern {Name(type)} {name}({list});");
        return name;
    }

    // An [UnsafeAccessor] extern for a member this assembly can't reach; its name.
    private string Declare(string kind, string member, string returns, string owner, string? parameter = null)
    {
        var name = "Access" + _next++;
        accessors.AppendLine($"        [{Accessor}(global::System.Runtime.CompilerServices.UnsafeAccessorKind.{kind}, Name = {Literal(member)})]");
        accessors.AppendLine($"        private static extern {returns} {name}({owner} o{(parameter is null ? "" : ", " + parameter + " v")});");
        return name;
    }

    // An accessor callers outside the class can use: public itself, on a public property.
    private static bool Public(IPropertySymbol property, IMethodSymbol? accessor) =>
        accessor is not null && property.DeclaredAccessibility == Accessibility.Public && accessor.DeclaredAccessibility == Accessibility.Public;

    private bool Usable(ITypeSymbol type) => !type.IsRefLikeType && laniakea.CanName(type);

    private static string Flags(Accessibility? access, bool isStatic, bool readOnly) =>
        ((access == Accessibility.Public ? 1 : 0) | (isStatic ? 2 : 0) | (readOnly ? 4 : 0)).ToString();

    private static Accessibility? Wider(Accessibility? a, Accessibility? b) =>
        a == Accessibility.Public || b == Accessibility.Public ? Accessibility.Public : a ?? b;

    private static string Name(ITypeSymbol type) => type.ToDisplayString(AttributeCode.Full);
    private static string Id(string name) => "@" + name;
    private static string Literal(string text) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, quote: true);
}
