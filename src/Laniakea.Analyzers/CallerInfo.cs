using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Laniakea.Analyzers;

/// <summary>
/// LUI006: a custom control attribute must hand the compiler's line and file
/// to <c>ControlAttribute</c>, or its rows sort to line 0 (and a partial class
/// mixes its files).
/// </summary>
internal static class CallerInfo
{
    public static void Check(SymbolAnalysisContext context, LaniakeaTypes types)
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } type) return;
        if (!types.IsControl(type.BaseType)) return;
        if (SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, types.Control.ContainingAssembly)) return;

        foreach (var constructor in type.InstanceConstructors)
        {
            if (constructor.DeclaredAccessibility != Accessibility.Public || constructor.IsImplicitlyDeclared && type.InstanceConstructors.Length > 1)
                continue;
            if (Has(constructor, "CallerLineNumberAttribute") && Has(constructor, "CallerFilePathAttribute")) continue;
            var where = constructor.Locations.FirstOrDefault(l => l.IsInSource) ?? type.Locations.FirstOrDefault() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(Rules.CallerInfo, where, type.Name));
            return;
        }
    }

    private static bool Has(IMethodSymbol constructor, string attribute) =>
        constructor.Parameters.Any(parameter => parameter.GetAttributes().Any(a => a.AttributeClass?.Name == attribute));
}
