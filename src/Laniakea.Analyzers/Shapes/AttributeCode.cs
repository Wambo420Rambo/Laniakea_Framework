using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Laniakea.Analyzers.Shapes;

/// <summary>Writes an attribute as the C# expression that builds it again: <c>new global::Laniakea.SliderAttribute(0F, 100F, 12, "S.cs") { Format = "0" }</c>.</summary>
internal static class AttributeCode
{
    public static readonly SymbolDisplayFormat Full = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    /// <summary>The attributes the menu may ask for, or null when one can't be written (the class is then read by reflection).</summary>
    public static string? All(ShapeContext laniakea, ISymbol member)
    {
        var parts = new List<string>();
        foreach (var attribute in member.GetAttributes())
        {
            if (!ShapeContext.IsLaniakeaAttribute(attribute.AttributeClass) && !ShapeTypes.IsKeptJson(attribute.AttributeClass)) continue;
            var code = One(laniakea, attribute);
            if (code is null) return null;
            parts.Add(code);
        }

        return parts.Count == 0 ? "global::System.Array.Empty<global::System.Attribute>()" : "new global::System.Attribute[] { " + string.Join(", ", parts) + " }";
    }

    private static string? One(ShapeContext laniakea, AttributeData attribute)
    {
        if (attribute.AttributeClass is not { } type || attribute.AttributeConstructor is not { } constructor) return null;
        if (!laniakea.CanName(type) || !laniakea.Reaches(constructor)) return null;
        var arguments = new List<string>();
        for (var i = 0; i < attribute.ConstructorArguments.Length; i++)
        {
            var parameter = constructor.Parameters[i].Type;
            var value = Constant(laniakea, attribute.ConstructorArguments[i]);
            if (value is null || !laniakea.CanName(parameter)) return null;
            arguments.Add("(" + parameter.ToDisplayString(Full) + ")" + value);
        }

        var named = new List<string>();
        foreach (var pair in attribute.NamedArguments)
        {
            var value = Constant(laniakea, pair.Value);
            if (value is null) return null;
            named.Add(SyntaxFacts.GetKeywordKind(pair.Key) != SyntaxKind.None ? "@" + pair.Key + " = " + value : pair.Key + " = " + value);
        }

        return "new " + type.ToDisplayString(Full) + "(" + string.Join(", ", arguments) + ")"
            + (named.Count == 0 ? "" : " { " + string.Join(", ", named) + " }");
    }

    /// <summary>A constant as C#: a literal, a cast enum value, typeof, or an array of those.</summary>
    private static string? Constant(ShapeContext laniakea, TypedConstant constant)
    {
        if (constant.Kind == TypedConstantKind.Error) return null;
        if (constant.Kind == TypedConstantKind.Array)
        {
            if (constant.IsNull) return "null";
            var type = ((IArrayTypeSymbol)constant.Type!).ElementType;
            if (!laniakea.CanName(type)) return null;
            var element = type.ToDisplayString(Full);
            var items = constant.Values.Select(item => Constant(laniakea, item)).ToList();
            if (items.Any(item => item is null)) return null;
            return "new " + element + "[] { " + string.Join(", ", items.Select(item => "(" + element + ")" + item)) + " }";
        }

        if (constant.IsNull) return "null";
        switch (constant.Kind)
        {
            case TypedConstantKind.Type:
                return constant.Value is ITypeSymbol t && laniakea.CanName(t, typeOf: true)
                    ? "typeof(" + t.ToDisplayString(Full) + ")" : null;
            case TypedConstantKind.Enum:
                return constant.Type is { } enumType && laniakea.CanName(enumType)
                    ? "((" + enumType.ToDisplayString(Full) + ")" + Literal(constant.Value) + ")" : null;
            default:
                return constant.Value is { } value ? Literal(value) : "null";
        }
    }

    private static string Literal(object? value) => value switch
    {
        null => "null",
        string text => SymbolDisplay.FormatLiteral(text, quote: true),
        char c => SymbolDisplay.FormatLiteral(c, quote: true),
        bool b => b ? "true" : "false",
        float f => float.IsNaN(f) ? "float.NaN" : float.IsPositiveInfinity(f) ? "float.PositiveInfinity" : float.IsNegativeInfinity(f) ? "float.NegativeInfinity"
            : f.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "F",
        double d => double.IsNaN(d) ? "double.NaN" : double.IsPositiveInfinity(d) ? "double.PositiveInfinity" : double.IsNegativeInfinity(d) ? "double.NegativeInfinity"
            : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "D",
        decimal m => m.ToString(System.Globalization.CultureInfo.InvariantCulture) + "M",
        long or int or short or sbyte => "(" + System.Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) + ")",
        ulong or uint or ushort or byte => System.Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!,
        _ => System.Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!,
    };
}
