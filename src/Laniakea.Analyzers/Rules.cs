using Microsoft.CodeAnalysis;

namespace Laniakea.Analyzers;

/// <summary>The checks, one id each. They say the same as the error Laniakea UI would give at start-up, but while you type.</summary>
internal static class Rules
{
    private const string Category = "Laniakea";

    public static readonly DiagnosticDescriptor Condition = new(
        "LUI001", "ShowIf or EnableIf names no bool member",
        "{0} = \"{1}\", but {2}",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "ShowIf and EnableIf name a public bool field or property of the same class, optionally with ! in front.");

    public static readonly DiagnosticDescriptor OnChange = new(
        "LUI002", "OnChange names no fitting method",
        "OnChange = \"{0}\", but {1} has no method {0}() or {0}({2} value)",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "OnChange names a method of the same class that takes no parameters or the new value.");

    public static readonly DiagnosticDescriptor OptionsOf = new(
        "LUI003", "OptionsOf names no row",
        "OptionsOf = \"{0}\", but {1} has no member {0} with a control attribute",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "OptionsOf names another row (a member with a control attribute) of the same class.");

    public static readonly DiagnosticDescriptor ItemsFrom = new(
        "LUI004", "ItemsFrom names nothing that gives strings",
        "ItemsFrom = \"{0}\", but {1} has no property, field or method {0} that gives strings (IEnumerable<string>)",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "ItemsFrom names a property, field or parameterless method of the same class that returns IEnumerable<string>.");

    public static readonly DiagnosticDescriptor TitleFrom = new(
        "LUI005", "TitleFrom names no string member of the item",
        "TitleFrom = \"{0}\", but {1} has no public string field or property {0}",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "TitleFrom names a public string field or property of the list's item class.");

    public static readonly DiagnosticDescriptor CallerInfo = new(
        "LUI006", "Custom control attribute without the caller's file and line",
        "{0} doesn't pass [CallerLineNumber] and [CallerFilePath] to ControlAttribute, so its rows can appear out of order",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "Rows are ordered by the line and file the compiler fills in. A custom control attribute's constructor needs [CallerLineNumber] int line = 0, [CallerFilePath] string file = \"\" and passes both to the base constructor.");

    public static readonly DiagnosticDescriptor SavedContainer = new(
        "LUI008", "Saved type has no generated JSON metadata",
        "Laniakea cannot generate JSON for '{0}' in this saved value; use a supported type or an accessible non-generic record",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "Trimmed and Native AOT builds require a supported saved type, including nested collection arguments.");

    public static readonly DiagnosticDescriptor SettingsRoot = new(
        "LUI007", "Settings root cannot be generated for trimming or Native AOT",
        "Laniakea cannot generate a description for settings root '{0}'; use a public or internal non-generic class with supported settings members",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "Trimmed or Native AOT apps cannot use the reflection fallback for an unnameable, generic or otherwise unsupported settings root. A non-generic class may still inherit from a closed generic base.");
}
