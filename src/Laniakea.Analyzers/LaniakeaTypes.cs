using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers;

/// <summary>Laniakea UI's and .NET's types the checks compare with, looked up once per compilation.</summary>
internal sealed class LaniakeaTypes(Compilation compilation, INamedTypeSymbol control)
{
    public Compilation Compilation { get; } = compilation;

    public INamedTypeSymbol Control { get; } = control;

    public INamedTypeSymbol? Section { get; } = compilation.GetTypeByMetadataName("Laniakea.SectionAttribute");

    /// <summary><c>IEnumerable&lt;string&gt;</c>.</summary>
    public INamedTypeSymbol? Strings { get; } = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1")
        ?.Construct(compilation.GetSpecialType(SpecialType.System_String));

    /// <summary>True for <c>[Toggle]</c>, <c>[Slider]</c>, … and custom control attributes.</summary>
    public bool IsControl(INamedTypeSymbol? type)
    {
        for (var t = type; t is not null; t = t.BaseType)
            if (SymbolEqualityComparer.Default.Equals(t, Control)) return true;
        return false;
    }

    /// <summary>Like <c>Type.IsAssignableFrom</c>: identity, a reference conversion or boxing; no numeric conversions.</summary>
    public bool Fits(ITypeSymbol from, ITypeSymbol to)
    {
        if (Compilation is not Microsoft.CodeAnalysis.CSharp.CSharpCompilation csharp) return true;
        var conversion = Microsoft.CodeAnalysis.CSharp.CSharpExtensions.ClassifyConversion(csharp, from, to);
        return conversion.IsIdentity || (conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing));
    }
}
