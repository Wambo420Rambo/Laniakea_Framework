using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Laniakea.Analyzers;

/// <summary>
/// Checks the member names in Laniakea UI's attributes while you type: the same
/// checks Laniakea UI makes when the menu is built (Model/Rows.cs, ItemSource.cs,
/// Lists/ListControl.cs), but as warnings in the editor and the build.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SettingsAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Rules.Condition, Rules.OnChange, Rules.OptionsOf, Rules.ItemsFrom, Rules.TitleFrom, Rules.CallerInfo);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var control = start.Compilation.GetTypeByMetadataName("Laniakea.ControlAttribute");
            if (control is null) return; // not a Laniakea UI app
            var types = new LaniakeaTypes(start.Compilation, control);
            start.RegisterSymbolAction(symbol => Member(symbol, types), SymbolKind.Field, SymbolKind.Property, SymbolKind.Method);
            start.RegisterSymbolAction(symbol => CallerInfo.Check(symbol, types), SymbolKind.NamedType);
        });
    }

    private static void Member(SymbolAnalysisContext context, LaniakeaTypes types)
    {
        var owner = context.Symbol.ContainingType;
        if (owner is null) return;
        foreach (var attribute in context.Symbol.GetAttributes())
        {
            var isControl = types.IsControl(attribute.AttributeClass);
            var isSection = SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.Section);
            if (!isControl && !isSection) continue;

            foreach (var argument in attribute.NamedArguments)
            {
                // Value throws for arrays (ZonePicker Zones = [...]); only string arguments name members.
                if (argument.Value.Kind == TypedConstantKind.Array) continue;
                if (argument.Value.Value is not string text || string.IsNullOrWhiteSpace(text)) continue;
                var problem = argument.Key switch
                {
                    "ShowIf" or "EnableIf" => Names.Condition(owner, text, argument.Key),
                    "OnChange" when isControl => Names.OnChange(owner, text.Trim(), MemberType(context.Symbol), types),
                    "OptionsOf" when isControl => Names.OptionsOf(owner, text.Trim(), types),
                    "ItemsFrom" when isControl => Names.ItemsFrom(owner, text.Trim(), types),
                    "TitleFrom" when isControl => Names.TitleFrom(attribute, text.Trim()),
                    _ => null,
                };
                if (problem is not null) context.ReportDiagnostic(Diagnostic.Create(problem.Value.Rule, Where(attribute, argument.Key, context), problem.Value.Arguments));
            }
        }
    }

    private static ITypeSymbol? MemberType(ISymbol member) => member switch
    {
        IFieldSymbol field => field.Type,
        IPropertySymbol property => property.Type,
        _ => null,
    };

    // The "Name = ..." part of the attribute, or the attribute, or the member.
    private static Location Where(AttributeData attribute, string name, SymbolAnalysisContext context)
    {
        if (attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken) is AttributeSyntax syntax)
        {
            var argument = syntax.ArgumentList?.Arguments.FirstOrDefault(a => a.NameEquals?.Name.Identifier.Text == name);
            return (argument ?? (SyntaxNode)syntax).GetLocation();
        }

        return context.Symbol.Locations.FirstOrDefault() ?? Location.None;
    }
}
