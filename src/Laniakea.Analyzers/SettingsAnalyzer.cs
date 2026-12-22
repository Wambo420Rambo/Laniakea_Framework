using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Laniakea.Analyzers.Shapes;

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
        ImmutableArray.Create(Rules.Condition, Rules.OnChange, Rules.OptionsOf, Rules.ItemsFrom, Rules.TitleFrom, Rules.CallerInfo, Rules.SettingsRoot, Rules.SavedContainer);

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
            if (PublishWithoutFallback(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions)
                && start.Compilation.GetTypeByMetadataName("Laniakea.LaniakeaMenu") is { } menu
                && ShapeContext.For(start.Compilation) is { } shapes)
            {
                start.RegisterOperationAction(op =>
                {
                    CheckSettingsRoot(op, menu, shapes);
                    var method = ((IInvocationOperation)op.Operation).TargetMethod;
                    if (method.Name == "Saved" && method.TypeArguments.Length == 1
                        && SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, menu.ContainingAssembly)
                        && SavedTypes.Unsupported(shapes, method.TypeArguments[0]) is { } problem)
                        op.ReportDiagnostic(ContainerDiagnostic(problem, op.Operation.Syntax.GetLocation()));
                }, OperationKind.Invocation);
                if (start.Compilation.GetTypeByMetadataName("Laniakea.SavedAttribute") is { } saved)
                    start.RegisterSymbolAction(symbol =>
                    {
                        if (MemberType(symbol.Symbol) is { } type
                            && symbol.Symbol.GetAttributes().Any(attr => SymbolEqualityComparer.Default.Equals(attr.AttributeClass, saved))
                            && SavedTypes.Unsupported(shapes, type) is { } problem)
                            symbol.ReportDiagnostic(ContainerDiagnostic(problem, symbol.Symbol.Locations[0]));
                    }, SymbolKind.Field, SymbolKind.Property);
            }
        });
    }

    private static Diagnostic ContainerDiagnostic(ITypeSymbol problem, Location location) =>
        Diagnostic.Create(Rules.SavedContainer, location, problem.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat));

    private static bool PublishWithoutFallback(AnalyzerConfigOptions options) =>
        Enabled(options, "PublishTrimmed") || Enabled(options, "PublishAot");

    private static bool Enabled(AnalyzerConfigOptions options, string property) =>
        options.TryGetValue("build_property." + property, out var value)
        && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);

    private static void CheckSettingsRoot(OperationAnalysisContext context, INamedTypeSymbol menu, ShapeContext shapes)
    {
        if (context.Operation is not IInvocationOperation { TargetMethod: { } method }
            || method.Name is not ("Create" or "Run")
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, menu)
            || method.TypeArguments.Length != 1)
            return;

        // The menu uses the runtime type. When a concrete construction is visible,
        // verify it even if the public call explicitly selected a broader TSettings.
        IOperation? settings = ((IInvocationOperation)context.Operation).Arguments
            .FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value;
        while (settings is IConversionOperation { OperatorMethod: null } conversion)
            settings = conversion.Operand;
        // A nonsealed variable or factory can carry a generated subtype. Don't infer
        // an exact runtime type from those expressions, even for a concrete static base.
        var root = settings is IObjectCreationOperation { Type: INamedTypeSymbol constructed }
            ? constructed : settings?.Type as INamedTypeSymbol;
        if (root is null || root.TypeKind != TypeKind.Class || root.IsAbstract
            || (settings is not IObjectCreationOperation && !root.IsSealed))
            return;

        if (!root.IsGenericType
            && (!SymbolEqualityComparer.Default.Equals(root.ContainingAssembly, shapes.Compilation.Assembly)
                || ShapeFile.CanGenerateRoot(shapes, root)))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Rules.SettingsRoot, context.Operation.Syntax.GetLocation(),
            root.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)));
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
