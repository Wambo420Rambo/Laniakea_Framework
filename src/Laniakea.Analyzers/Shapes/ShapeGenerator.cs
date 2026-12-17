using System.Collections.Generic;
using System.Collections.Immutable;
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
/// an edit that changes no settings class leaves every output cached, and an edit
/// to one settings class re-emits only that class's file.
/// <para>Classes are found with a syntax provider, not <c>ForAttributeWithMetadataName</c>:
/// a custom control's attribute derives from <c>ControlAttribute</c> under a name only
/// the user's code knows, so there is no fixed list of attribute names to ask for.
/// The predicate stays syntax-only and the transform drops a class after one cached
/// look at its base classes.</para>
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

        // A partial class comes once per declaration and a Saved<T> type once per call: the same
        // file each time. One per hint, then one output per file, so a change to one settings
        // class re-emits only its own file.
        var files = classes.Collect().Combine(saved.Collect())
            .SelectMany(static (found, _) => Distinct(found.Left.AddRange(found.Right)))
            .WithTrackingName(FileStep);
        context.RegisterSourceOutput(files, static (output, file) => output.AddSource(file.Hint + ".g.cs", file.Code));
    }

    public const string FileStep = "LaniakeaFiles";

    private static ImmutableArray<ShapeFile> Distinct(ImmutableArray<ShapeFile?> found)
    {
        var done = new HashSet<string>();
        var files = ImmutableArray.CreateBuilder<ShapeFile>(found.Length);
        foreach (var file in found)
            if (file is not null && done.Add(file.Hint)) files.Add(file);
        return files.ToImmutable();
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
