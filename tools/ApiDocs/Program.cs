using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// Generates the API reference from the XML documentation files that the
// compiler writes for Laniakea UI and Laniakea.Bridge. Run from the repository root:
//   dotnet run --project tools/ApiDocs
// The output is the site's docs-site/docs/api/laniakea.md, laniakea-bridge.md and
// coverage.md. The plain Markdown is written to a temporary folder first.

var root = FindRoot();
var output = Path.Combine(Path.GetTempPath(), "laniakea-apidocs-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(output);

var reports = new[]
{
    Generate(typeof(Laniakea.LaniakeaMenu).Assembly, "Laniakea", Path.Combine(output, "Laniakea.md"), root),
    Generate(typeof(Laniakea.Bridge.LaniakeaLink).Assembly, "Laniakea.Bridge", Path.Combine(output, "Laniakea.Bridge.md"), root),
};

var coverage = new StringBuilder();
coverage.AppendLine("# API reference coverage");
coverage.AppendLine();
coverage.AppendLine("Generated from the XML documentation in the built assemblies by");
coverage.AppendLine("`dotnet run --project tools/ApiDocs`. Do not edit the generated pages by hand.");
coverage.AppendLine();
coverage.AppendLine("| Assembly | Public types | Types with docs | Public members | Direct XML docs | Generated/implicit | Gaps |");
coverage.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
foreach (var report in reports)
    coverage.AppendLine($"| {report.Assembly} | {report.Types} | {report.TypesDocumented} | {report.Members} | {report.MembersDocumented} | {report.Generated} | {report.Members - report.MembersDocumented - report.Generated} |");

coverage.AppendLine();
coverage.AppendLine("Direct XML docs measures entry presence, not quality or behavioral coverage. Inherited-only entries");
coverage.AppendLine("may point to the base declaration rather than repeat it. Positional record properties");
coverage.AppendLine("and primary constructors are synthesized; compiler-generated record members (`Equals`,");
coverage.AppendLine("`GetHashCode`, `ToString`, `Deconstruct`, `<Clone>$`) and implicit parameterless");
coverage.AppendLine("constructors are also listed as generated/implicit rather than as gaps.");
foreach (var report in reports.Where(r => r.Missing.Count > 0))
{
    coverage.AppendLine();
    coverage.AppendLine($"## {report.Assembly} gaps");
    coverage.AppendLine();
    foreach (var missing in report.Missing)
        coverage.AppendLine("- `" + missing + "`");
}

File.WriteAllText(Path.Combine(output, "coverage.md"), coverage.ToString());

// The same pages for the docs site (docs-site/docs/api). The site reads Markdown
// as MDX, so outside code a "<" or "{" (List<T>, {0}) is escaped.
var site = Path.Combine(root, "docs-site", "docs", "api");
Directory.CreateDirectory(site);
foreach (var (source, page, title, label, description) in new[]
{
    ("Laniakea.md", "laniakea.md", "Laniakea UI API reference", "Laniakea UI", "Declared API members and types in the Laniakea package, generated from its XML documentation."),
    ("Laniakea.Bridge.md", "laniakea-bridge.md", "Laniakea.Bridge API reference", "Laniakea.Bridge", "Declared API members and types in the Laniakea.Bridge package (the game side), generated from its XML documentation."),
    ("coverage.md", "coverage.md", "API reference coverage", "Coverage", "How much of the public API has hand-written XML documentation."),
})
{
    var body = ForMdx(File.ReadAllText(Path.Combine(output, source)).Replace("\r\n", "\n")); // LF on every OS: no line-ending churn
    var firstLine = body.IndexOf('\n') + 1; // the "# ..." title stays first, so the site uses it
    File.WriteAllText(Path.Combine(site, page),
        "---\n" +
        $"title: {title}\n" +
        $"sidebar_label: {label}\n" +
        $"description: {description}\n" +
        "---\n\n" +
        body[..firstLine] + "\n" +
        ":::note Source reference\n" +
        "This reference is generated from the repository build, not the [stable NuGet packages](../getting-started/installation.md). " +
        "When `main` is ahead of the published packages, this reference can include unreleased APIs. " +
        "Regenerate with `dotnet run --project tools/ApiDocs`; don't edit these pages by hand.\n:::\n" +
        body[firstLine..].TrimEnd() + "\n");
}

Directory.Delete(output, recursive: true);

// Escapes what MDX would read as JSX or an expression, outside code spans and fenced blocks.
static string ForMdx(string markdown)
{
    var result = new StringBuilder();
    var fenced = false;
    foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
    {
        if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            fenced = !fenced;
            result.Append(line).Append('\n');
            continue;
        }

        if (fenced)
        {
            result.Append(line).Append('\n');
            continue;
        }

        var inCode = false;
        foreach (var c in line)
        {
            if (c == '`') inCode = !inCode;
            if (!inCode && c is '<' or '>' or '{' or '}')
                result.Append(c switch { '<' => "&lt;", '>' => "&gt;", '{' => "&#123;", _ => "&#125;" });
            else
                result.Append(c);
        }

        result.Append('\n');
    }

    return result.ToString();
}

Console.WriteLine($"Wrote {site}:");
foreach (var report in reports)
    Console.WriteLine($"  {report.Assembly}: {report.TypesDocumented}/{report.Types} types, {report.MembersDocumented}/{report.Members} direct member docs, {report.Generated} generated/implicit, {report.Missing.Count} gaps");

static string FindRoot()
{
    var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Laniakea.slnx")))
        directory = directory.Parent;
    return directory?.FullName
        ?? throw new InvalidOperationException("Run this from inside the Laniakea UI repository (Laniakea.slnx not found).");
}

static Report Generate(Assembly assembly, string label, string file, string root)
{
    var xmlPath = Path.ChangeExtension(assembly.Location, ".xml");
    if (!File.Exists(xmlPath))
        xmlPath = Path.Combine(root, "src", label, "bin", "Debug", "net10.0-windows", label + ".xml");
    if (!File.Exists(xmlPath))
        throw new FileNotFoundException("The XML documentation file was not built.", xmlPath);

    var docs = XDocument.Load(xmlPath)
        .Descendants("member")
        .Where(element => element.Attribute("name") is not null)
        .ToDictionary(element => element.Attribute("name")!.Value, element => element);

    var types = assembly.GetExportedTypes().OrderBy(type => type.FullName, StringComparer.Ordinal).ToList();
    var text = new StringBuilder();
    text.AppendLine($"# {label} API reference");
    text.AppendLine();
    text.AppendLine($"Generated from `{Path.GetFileName(xmlPath)}` by `dotnet run --project tools/ApiDocs`.");
    text.AppendLine("Entries cover exported types and their declared API, plus offered extension hooks; entries without a hand-written XML");
    text.AppendLine("comment are marked as gaps instead of being silently omitted.");
    text.AppendLine();
    text.AppendLine("## Coverage");
    text.AppendLine();
    text.AppendLine("| Public types | Types with docs | Public members | Direct XML docs | Generated/implicit | Gaps |");
    text.AppendLine("|---:|---:|---:|---:|---:|---:|");

    var members = 0;
    var documented = 0;
    var generated = 0;
    var missing = new List<string>();
    var typeLines = new List<string>();
    var memberLines = new List<string>();
    var documentedTypes = 0;

    foreach (var type in types)
    {
        var typeId = "T:" + DocTypeName(type);
        var typeDoc = docs.GetValueOrDefault(typeId);
        if (typeDoc is not null) documentedTypes++;
        else missing.Add(typeId);

        typeLines.Add("## " + FullDisplayName(type));
        typeLines.Add("");
        typeLines.Add(TypeSignature(type));
        typeLines.Add("");
        typeLines.Add(TypeDoc(typeDoc, type));
        typeLines.Add("");

        var typeMembers = Members(type);
        if (typeMembers.Count == 0) continue;
        typeLines.Add("### Members");
        typeLines.Add("");

        foreach (var member in typeMembers)
        {
            members++;
            var id = DocId(member, type);
            var doc = docs.GetValueOrDefault(id);
            string? synthesized = null;
            if (doc is not null) documented++;
            else if ((synthesized = SynthesizedDoc(member, type, typeDoc)) is not null) generated++;
            else missing.Add(id);

            typeLines.Add("#### `" + Signature(member, type) + "`");
            typeLines.Add("");
            typeLines.Add(MemberDoc(doc, member, synthesized));
            if (member.DeclaringType == typeof(Laniakea.LaniakeaFrame) && member.Name == nameof(Laniakea.LaniakeaFrame.CompleteFrame))
                typeLines.Add("\nAvailable in Laniakea 1.5.0 and later.");
            typeLines.Add("");
        }
    }

    text.AppendLine($"| {types.Count} | {documentedTypes} | {members} | {documented} | {generated} | {members - documented - generated} |");
    text.AppendLine();
    text.AppendLine("## Types");
    text.AppendLine();
    text.AppendLine(string.Join("\n", typeLines));
    File.WriteAllText(file, text.ToString());

    return new Report(label, file, types.Count, documentedTypes, members, documented, generated, missing);
}

static List<MemberInfo> Members(Type type)
{
    const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    var list = new List<MemberInfo>();
    foreach (var member in type.GetMembers(flags))
    {
        if (member is Type) continue;
        if (member is MethodInfo { IsSpecialName: true, Name: not ("op_Implicit" or "op_Explicit") }) continue;
        if (member is FieldInfo { IsSpecialName: true }) continue;
        list.Add(member);
    }

    if (!type.IsSealed)
        foreach (var member in type.GetMembers(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            if (member is MethodBase { IsFamily: true } or MethodBase { IsFamilyOrAssembly: true })
                list.Add(member);

    return list
        .OrderBy(member => member is ConstructorInfo ? 0 : 1)
        .ThenBy(member => member.Name, StringComparer.Ordinal)
        .ThenBy(member => Signature(member, type), StringComparer.Ordinal)
        .ToList();
}

static string TypeDoc(XElement? doc, Type type)
{
    if (doc is null)
        return "_No XML doc comment; this type is a documentation gap._";

    var text = new StringBuilder();
    text.Append(Render(doc.Element("summary")));
    var remarks = Render(doc.Element("remarks"));
    if (remarks.Length > 0) text.Append("\n\n").Append(remarks);
    var parameters = doc.Elements("param").ToList();
    if (parameters.Count > 0)
    {
        text.Append("\n\n");
        foreach (var parameter in parameters)
            text.Append("- `").Append(parameter.Attribute("name")?.Value).Append("`: ")
                .Append(Render(parameter)).Append('\n');
    }
    var typeParameters = doc.Elements("typeparam").ToList();
    if (typeParameters.Count > 0)
    {
        text.Append("\n\n");
        foreach (var parameter in typeParameters)
            text.Append("- `").Append(parameter.Attribute("name")?.Value).Append("`: ")
                .Append(Render(parameter)).Append('\n');
    }
    if (text.Length == 0) text.Append("_The XML doc comment has no summary._");
    return text.ToString().Trim();
}

static string MemberDoc(XElement? doc, MemberInfo member, string? synthesized)
{
    if (doc is null)
        return synthesized ?? "_No XML doc comment; this member is a documentation gap._";
    if (doc.Element("inheritdoc") is not null && doc.Element("summary") is null)
        return "_Inherited documentation (`<inheritdoc/>`)._";

    var text = new StringBuilder();
    var summary = Render(doc.Element("summary"));
    if (summary.Length > 0) text.Append(summary);
    var remarks = Render(doc.Element("remarks"));
    if (remarks.Length > 0) text.Append("\n\n").Append(remarks);

    var parameters = doc.Elements("param").ToList();
    if (parameters.Count > 0)
    {
        text.Append("\n\n");
        foreach (var parameter in parameters)
            text.Append("- `").Append(parameter.Attribute("name")?.Value).Append("`: ")
                .Append(Render(parameter)).Append('\n');
    }

    var typeParameters = doc.Elements("typeparam").ToList();
    if (typeParameters.Count > 0)
    {
        text.Append("\n\n");
        foreach (var parameter in typeParameters)
            text.Append("- `").Append(parameter.Attribute("name")?.Value).Append("`: ")
                .Append(Render(parameter)).Append('\n');
    }

    var returns = Render(doc.Element("returns"));
    if (returns.Length > 0) text.Append("\n\n**Returns:** ").Append(returns);

    var exceptions = doc.Elements("exception").ToList();
    if (exceptions.Count > 0)
    {
        text.Append("\n\n");
        foreach (var exception in exceptions)
            text.Append("- `").Append(ShortCref(exception.Attribute("cref")?.Value)).Append("`: ")
                .Append(Render(exception)).Append('\n');
    }

    var example = Render(doc.Element("example"));
    if (example.Length > 0) text.Append("\n\n").Append(example);

    if (text.Length == 0) text.Append("_The XML doc comment has no summary._");
    return text.ToString().Trim();
}

static string? SynthesizedDoc(MemberInfo member, Type type, XElement? typeDoc)
{
    if (member is ConstructorInfo constructor)
    {
        if (constructor.GetParameters().Length == 0)
            return "_Implicit parameterless constructor._";

        if (IsRecord(type) && constructor.GetParameters().All(parameter =>
                type.GetProperties().Any(property => property.Name == parameter.Name && property.PropertyType == parameter.ParameterType)))
            return "_The primary constructor of the record; its parameters are named after its documented properties._";
    }

    if (member is PropertyInfo property)
    {
        if (property.Name == "EqualityContract")
            return "_Compiler-generated record member (the equality contract)._";

        var positional = IsRecord(type) && type.GetConstructors()
            .Any(info => info.GetParameters().Any(p => p.Name == property.Name && p.ParameterType == property.PropertyType));
        if (positional)
        {
            var parameter = typeDoc?.Elements("param").FirstOrDefault(element =>
                string.Equals(element.Attribute("name")?.Value, property.Name, StringComparison.Ordinal));
            var described = parameter is null ? "" : Render(parameter) + "\n\n";
            return described + "_The positional record property for this parameter; the record type documents its meaning._";
        }
    }

    if (IsRecord(type))
    {
        if (member is MethodInfo { Name: "Equals" or "GetHashCode" or "ToString" or "Deconstruct" or "<Clone>$" or "PrintMembers" or "op_Equality" or "op_Inequality" }
            || member is FieldInfo { Name: "EqualityContract" })
            return "_Compiler-generated record member; its value and equality follow the record's parameters._";
    }

    return null;
}

static bool IsRecord(Type type) => type.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;

static string Render(XElement? element)
{
    if (element is null) return "";
    var text = new StringBuilder();
    foreach (var node in element.Nodes())
    {
        switch (node)
        {
            case XText textNode:
                text.Append(textNode.Value);
                break;
            case XElement child:
                switch (child.Name.LocalName)
                {
                    case "see":
                    case "seealso":
                        var cref = child.Attribute("cref")?.Value;
                        var langword = child.Attribute("langword")?.Value;
                        text.Append('`').Append(langword ?? (cref is null ? child.Value : ShortCref(cref))).Append('`');
                        break;
                    case "paramref":
                    case "typeparamref":
                        text.Append('`').Append(child.Attribute("name")?.Value).Append('`');
                        break;
                    case "c":
                        text.Append('`').Append(child.Value).Append('`');
                        break;
                    case "code":
                        text.Append("\n\n```csharp\n").Append(Dedent(child.Value)).Append("\n```\n\n");
                        break;
                    case "para":
                        text.Append("\n\n").Append(Render(child)).Append("\n\n");
                        break;
                    case "br":
                        text.Append('\n');
                        break;
                    case "list":
                        RenderList(text, child);
                        break;
                    case "b":
                    case "strong":
                        text.Append("**").Append(Render(child)).Append("**");
                        break;
                    case "i":
                    case "em":
                        text.Append('*').Append(Render(child)).Append('*');
                        break;
                    default:
                        text.Append(Render(child));
                        break;
                }
                break;
        }
    }

    var value = text.ToString();
    value = Regex.Replace(value, "[ \\t]+\\n", "\n");
    value = Regex.Replace(value, "\\n{3,}", "\n\n");
    return StripIndent(value).Trim();
}

static string Dedent(string text)
{
    var lines = text.Replace("\r\n", "\n").Trim('\n').Split('\n');
    var indent = lines.Where(line => line.Trim().Length > 0)
        .Select(line => line.Length - line.TrimStart().Length)
        .DefaultIfEmpty(0).Min();
    return string.Join("\n", lines.Select(line => line.Length >= indent ? line[indent..].TrimEnd() : line.TrimEnd()));
}

static string StripIndent(string text)
{
    var lines = text.Split('\n');
    var inCode = false;
    for (var i = 0; i < lines.Length; i++)
    {
        if (lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            inCode = !inCode;
            continue;
        }
        if (!inCode) lines[i] = lines[i].TrimStart();
    }
    return string.Join("\n", lines);
}

static string ShortCref(string? cref)
{
    if (string.IsNullOrEmpty(cref)) return "?";
    var name = cref!.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
    var paren = name.IndexOf('(');
    if (paren >= 0) name = name[..paren];
    var dot = name.LastIndexOf('.');
    if (dot >= 0) name = name[(dot + 1)..];
    name = Regex.Replace(name, @"``(\d+)", match => GenericArgs(name, int.Parse(match.Groups[1].Value), method: true));
    name = Regex.Replace(name, @"`(\d+)", match => GenericArgs(name, int.Parse(match.Groups[1].Value), method: false));
    return name.Replace("``", "").Replace("`", "");
}

static string GenericArgs(string name, int count, bool method)
{
    if (count == 1)
    {
        if (!method && name.EndsWith("LaniakeaApp", StringComparison.Ordinal)) return "<TSettings>";
        if (!method && name.EndsWith("ControlAttribute", StringComparison.Ordinal)) return "<TControl>";
        return "<T>";
    }

    return "<" + string.Join(", ", Enumerable.Range(1, count).Select(index => "T" + index)) + ">";
}

static void RenderList(StringBuilder text, XElement list)
{
    var items = list.Elements("item").ToList();
    if (items.Count == 0) return;
    text.Append('\n');
    foreach (var item in items)
    {
        var term = Render(item.Element("term"));
        var description = Render(item.Element("description"));
        text.Append("- ");
        if (term.Length > 0) text.Append(term).Append(term.EndsWith(':') ? " " : ": ");
        text.Append(description).Append('\n');
    }
}

static string DocId(MemberInfo member, Type declaring)
{
    var type = DocTypeName(declaring);
    return member switch
    {
        ConstructorInfo constructor =>
            $"M:{type}.#ctor{ParameterList(constructor)}",
        MethodInfo method =>
            $"M:{type}.{method.Name}{(method.IsGenericMethod ? "``" + method.GetGenericArguments().Length : "")}{ParameterList(method)}{(method.Name is "op_Explicit" or "op_Implicit" ? "~" + DocParamType(method.ReturnType, method) : "")}",
        PropertyInfo property =>
            $"P:{type}.{property.Name}{(property.GetIndexParameters().Length == 0 ? "" : "(" + string.Join(",", property.GetIndexParameters().Select(p => DocParamType(p.ParameterType, property.GetMethod!))) + ")")}",
        FieldInfo field => $"F:{type}.{field.Name}",
        EventInfo @event => $"E:{type}.{@event.Name}",
        _ => "?:",
    };
}

static string ParameterList(MethodBase method)
{
    var parameters = method.GetParameters();
    return parameters.Length == 0
        ? ""
        : "(" + string.Join(",", parameters.Select(p => DocParamType(p.ParameterType, method))) + ")";
}

static string DocTypeName(Type type)
{
    if (type.IsNested) return DocTypeName(type.DeclaringType!) + "." + type.Name;
    return (type.Namespace is null ? "" : type.Namespace + ".") + type.Name;
}

static string DocParamType(Type type, MethodBase method)
{
    if (type.IsByRef) return DocParamType(type.GetElementType()!, method) + "@";
    if (type.IsArray) return DocParamType(type.GetElementType()!, method) + "[]";
    if (type.IsPointer) return DocParamType(type.GetElementType()!, method) + "*";
    if (type.IsGenericParameter)
    {
        var prefix = type.DeclaringMethod is not null ? "``" : "`";
        return prefix + type.GenericParameterPosition;
    }

    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        var name = (definition.Namespace is null ? "" : definition.Namespace + ".") + definition.Name;
        var tick = name.IndexOf('`');
        if (tick >= 0) name = name[..tick];
        return name + "{" + string.Join(",", type.GetGenericArguments().Select(argument => DocParamType(argument, method))) + "}";
    }

    return (type.Namespace is null ? "" : type.Namespace + ".") + type.Name;
}

static string TypeSignature(Type type)
{
    var kind = type.IsEnum ? "enum" : type.IsInterface ? "interface" : type.IsValueType ? "struct"
        : typeof(Delegate).IsAssignableFrom(type) ? "delegate"
        : type.IsAbstract && type.IsSealed ? "static class" : type.IsAbstract ? "abstract class"
        : type.IsSealed ? "sealed class" : "class";
    var generic = type.IsGenericTypeDefinition
        ? "<" + string.Join(", ", type.GetGenericArguments().Select(argument => argument.Name)) + ">"
        : "";
    var bases = new List<string>();
    if (type.BaseType is { } baseType && baseType != typeof(object) && baseType != typeof(ValueType) && baseType != typeof(Enum) && baseType != typeof(MulticastDelegate))
        bases.Add(TypeName(baseType));
    bases.AddRange(type.GetInterfaces().Where(i => i.IsPublic).Select(TypeName));
    return type.IsEnum
        ? $"public enum {DisplayTypeName(type)}"
        : $"public {kind} {DisplayTypeName(type)}{generic}{(bases.Count == 0 ? "" : " : " + string.Join(", ", bases))}"
            + Constraints(type.GetGenericArguments());
}

static string DisplayTypeName(Type type)
{
    if (!type.IsNested) return PlainName(type);
    return DisplayTypeName(type.DeclaringType!) + "." + PlainName(type);
}

static string PlainName(Type type)
{
    var name = type.Name;
    var tick = name.IndexOf('`');
    return tick < 0 ? name : name[..tick];
}

static string LocalTypeName(Type type) => DisplayTypeName(type)
    + (type.IsGenericTypeDefinition ? "<" + string.Join(", ", type.GetGenericArguments().Select(argument => argument.Name)) + ">" : "");

static string FullDisplayName(Type type)
{
    var name = type.IsNested ? FullDisplayName(type.DeclaringType!) + "." + PlainName(type)
        : (type.Namespace is null ? "" : type.Namespace + ".") + PlainName(type);
    if (!type.IsGenericTypeDefinition) return name;
    return name + "<" + string.Join(", ", type.GetGenericArguments().Select(argument => argument.Name)) + ">";
}

static string Signature(MemberInfo member, Type declaring)
{
    return member switch
    {
        ConstructorInfo constructor =>
            $"public {LocalTypeName(declaring)}(" + Parameters(constructor.GetParameters()) + ")",
        MethodInfo method when method.Name is "op_Implicit" or "op_Explicit" =>
            $"public static {(method.Name == "op_Implicit" ? "implicit" : "explicit")} operator {TypeName(method.ReturnType)}({Parameters(method.GetParameters())})",
        MethodInfo method =>
            (method.IsFamily ? "protected " : "public ")
            + (method.IsStatic ? "static " : method.IsAbstract ? "abstract " : method.IsVirtual && !method.IsFinal && method.GetBaseDefinition() == method ? "virtual " : "")
            + DisplayNullability(method.ReturnType, new NullabilityInfoContext().Create(method.ReturnParameter)) + " " + method.Name
            + (method.IsGenericMethod ? "<" + string.Join(", ", method.GetGenericArguments().Select(a => a.Name)) + ">" : "")
            + "(" + Parameters(method.GetParameters()) + ")" + Constraints(method.GetGenericArguments()),
        PropertyInfo property =>
            "public " + (property.GetMethod?.IsStatic == true || property.SetMethod?.IsStatic == true ? "static " : "")
            + DisplayNullability(property.PropertyType, new NullabilityInfoContext().Create(property)) + " " + PropertyName(property) + " {"
            + (property.GetMethod?.IsPublic == true ? " get;" : "")
            + (property.SetMethod?.IsPublic == true ? (property.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(t => t.Name == "IsExternalInit") ? " init;" : " set;") : "")
            + " }",
        FieldInfo field =>
            "public " + (field.IsLiteral ? "const " : field.IsStatic && field.IsInitOnly ? "static readonly " : field.IsStatic ? "static " : "")
            + TypeName(field.FieldType) + " " + field.Name,
        EventInfo @event => "public " + (@event.AddMethod?.IsStatic == true ? "static " : "") + "event " + DisplayNullability(@event.EventHandlerType!, new NullabilityInfoContext().Create(@event)) + " " + @event.Name,
        _ => member.Name,
    };
}

static string Constraints(IEnumerable<Type> parameters)
{
    var clauses = new List<string>();
    foreach (var parameter in parameters.Where(parameter => parameter.IsGenericParameter))
    {
        var flags = parameter.GenericParameterAttributes;
        var constraints = new List<string>();
        var isValueType = flags.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint);
        if (isValueType)
            constraints.Add(parameter.CustomAttributes.Any(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.IsUnmanagedAttribute") ? "unmanaged" : "struct");
        else if (flags.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint))
            constraints.Add("class");
        constraints.AddRange(parameter.GetGenericParameterConstraints()
            .Where(type => !isValueType || type != typeof(ValueType))
            .Select(TypeName));
        if (!isValueType && flags.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint))
            constraints.Add("new()");
        if (constraints.Count > 0) clauses.Add($" where {parameter.Name} : {string.Join(", ", constraints)}");
    }
    return string.Concat(clauses);
}

static string PropertyName(PropertyInfo property) => property.GetIndexParameters() is { Length: > 0 } index
    ? "this[" + Parameters(index) + "]"
    : property.Name;

static string Parameters(IEnumerable<ParameterInfo> parameters)
{
    return string.Join(", ", parameters.Select(parameter =>
    {
        var prefix = parameter.IsOut ? "out "
            : parameter.ParameterType.IsByRef ? (parameter.IsIn ? "in " : "ref ")
            : parameter.IsDefined(typeof(ParamArrayAttribute), inherit: false) ? "params " : "";
        var type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
        var value = prefix + DisplayNullability(type, new NullabilityInfoContext().Create(parameter)) + " " + parameter.Name;
        if (parameter.HasDefaultValue)
            value += " = " + Default(parameter.DefaultValue, type);
        return value;
    }));
}

static string DisplayNullability(Type type, NullabilityInfo? info) => TypeNameCore(type, info)
    + (!type.IsValueType && !type.IsPointer && !type.IsByRef && info?.ReadState == NullabilityState.Nullable ? "?" : "");

static string Default(object? value, Type type) => value is null && (type.IsGenericParameter || (type.IsValueType && Nullable.GetUnderlyingType(type) is null))
    ? "default"
    : value switch
{
    null => "null",
    string text => "\"" + text + "\"",
    bool boolean => boolean ? "true" : "false",
    _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "null",
};

static string TypeName(Type type) => TypeNameCore(type, null);

static string TypeNameCore(Type type, NullabilityInfo? info)
{
    if (type.IsByRef) return DisplayNullability(type.GetElementType()!, info);
    if (type.IsArray) return DisplayNullability(type.GetElementType()!, info?.ElementType) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
    if (type.IsPointer) return TypeName(type.GetElementType()!) + "*";
    if (type.IsGenericParameter) return type.Name;
    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        if (definition == typeof(Nullable<>)) return TypeName(type.GetGenericArguments()[0]) + "?";
        var name = definition.Name;
        var tick = name.IndexOf('`');
        if (tick >= 0) name = name[..tick];
        return Alias(definition.Namespace, name) + "<" + string.Join(", ", type.GetGenericArguments().Select((argument, index) => DisplayNullability(argument, info?.GenericTypeArguments.ElementAtOrDefault(index)))) + ">";
    }

    if (type.IsNested) return TypeName(type.DeclaringType!) + "." + type.Name;
    return Alias(type.Namespace, type.Name);
}

static string Alias(string? space, string name) => (space, name) switch
{
    ("System", "Boolean") => "bool",
    ("System", "Byte") => "byte",
    ("System", "SByte") => "sbyte",
    ("System", "Int16") => "short",
    ("System", "UInt16") => "ushort",
    ("System", "Int32") => "int",
    ("System", "UInt32") => "uint",
    ("System", "Int64") => "long",
    ("System", "UInt64") => "ulong",
    ("System", "Single") => "float",
    ("System", "Double") => "double",
    ("System", "Decimal") => "decimal",
    ("System", "Char") => "char",
    ("System", "String") => "string",
    ("System", "Object") => "object",
    ("System", "Void") => "void",
    ("System", "IntPtr") => "nint",
    ("System", "UIntPtr") => "nuint",
    ("System.Numerics", "Vector2") => "Vector2",
    ("System.Numerics", "Vector4") => "Vector4",
    _ => space is null or "System" or "System.Collections.Generic" ? name : space + "." + name,
};

internal sealed record Report(string Assembly, string File, int Types, int TypesDocumented, int Members, int MembersDocumented, int Generated, List<string> Missing);
