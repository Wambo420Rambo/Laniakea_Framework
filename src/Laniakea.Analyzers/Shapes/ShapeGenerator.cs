using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Laniakea.Analyzers.Shapes;

/// <summary>
/// Writes, at compile time, the members of every settings class (a class with
/// Laniakea UI attributes on its members, or a base class with them): names, types,
/// attributes and typed get/set/call delegates, plus the data classes and
/// collections its saved members hold and the types of <c>menu.Saved&lt;T&gt;</c>
/// calls. Registered with <c>Laniakea.Generated.LaniakeaShapes</c> at start-up, so
/// the menu reads the class without reflection; that makes trimming and Native
/// AOT possible. A class the generator can't describe is read by reflection
/// in a normal build.
/// </summary>
/// <remarks>
/// Incremental: each class becomes a <see cref="ShapeFile"/> of plain strings, so
/// an edit that changes no settings class leaves every output cached.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class ShapeGenerator : IIncrementalGenerator
{
    public const string ClassStep = "LaniakeaShapeFiles";
    public const string SavedStep = "LaniakeaSavedFiles";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var classes = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax && MayHoldSettings((TypeDeclarationSyntax)node),
                static (syntax, token) => ShapeFile.ForClass(syntax, token))
            .Where(static file => file is not null)
            .WithTrackingName(ClassStep);

        var saved = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax { Expression: var called } && Called(called) == "Saved",
                static (syntax, token) => ShapeFile.ForSaved(syntax, token))
            .Where(static file => file is not null)
            .WithTrackingName(SavedStep);

        context.RegisterSourceOutput(classes.Collect().Combine(saved.Collect()), static (output, files) =>
        {
            var done = new HashSet<string>();
            foreach (var file in files.Left.Concat(files.Right))
                if (done.Add(file!.Hint)) output.AddSource(file.Hint + ".g.cs", file.Code);
        });
    }

    // Cheap, syntax only: attributes on a member (or a record parameter), or a base class that may have them.
    private static bool MayHoldSettings(TypeDeclarationSyntax type) =>
        type.BaseList is not null
        || type.Members.Any(member => member.AttributeLists.Count > 0)
        || type.ParameterList?.Parameters.Any(parameter => parameter.AttributeLists.Count > 0) == true;

    private static string? Called(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        SimpleNameSyntax name => name.Identifier.Text,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
        _ => null,
    };
}
