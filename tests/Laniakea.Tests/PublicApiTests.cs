using System.Globalization;
using System.Reflection;
using System.Text;

namespace Laniakea.Tests;

/// <summary>
/// The public surface, written out and compared with PublicApi.txt. A change to
/// it fails here until PublicApi.txt is updated in the same change (the test
/// writes PublicApi.received.txt next to it to copy from), so nothing public
/// changes by accident.
/// </summary>
public class PublicApiTests
{
    private static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../"));

    [Fact]
    public void The_public_api_matches_PublicApi_txt() =>
        Matches(typeof(LaniakeaMenu).Assembly, "PublicApi");

    /// <summary>
    /// The game side is a separate package that plugins compile against, so its
    /// surface is frozen the same way (BridgePublicApi.txt).
    /// </summary>
    [Fact]
    public void The_bridge_public_api_matches_BridgePublicApi_txt() =>
        Matches(typeof(Laniakea.Bridge.LaniakeaLink).Assembly, "BridgePublicApi");

    private static void Matches(Assembly assembly, string file)
    {
        var actual = Describe(assembly);
        var expectedPath = Path.Combine(Folder, file + ".txt");
        var expected = File.Exists(expectedPath) ? File.ReadAllText(expectedPath).ReplaceLineEndings("\n") : "";
        var received = Path.Combine(Folder, file + ".received.txt");
        if (actual == expected)
        {
            File.Delete(received);
            return;
        }

        File.WriteAllText(received, actual);
        var added = actual.Split('\n').Except(expected.Split('\n')).Take(20);
        var removed = expected.Split('\n').Except(actual.Split('\n')).Take(20);
        Assert.Fail($"The public API of {assembly.GetName().Name} changed. If that's intended, copy {file}.received.txt over {file}.txt.\n"
            + "Added:\n  " + string.Join("\n  ", added) + "\nRemoved:\n  " + string.Join("\n  ", removed));
    }

    internal static string Describe(Assembly assembly)
    {
        var lines = new List<string>();
        foreach (var type in assembly.GetExportedTypes())
        {
            lines.Add(Kind(type) + " " + Name(type) + Bases(type));
            const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var member in type.GetMembers(Flags))
            {
                var text = Member(member);
                if (text is not null) lines.Add(Name(type) + "." + text);
            }

            foreach (var member in type.GetMembers(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                if (member is MethodBase { IsFamily: true } or MethodBase { IsFamilyOrAssembly: true } && !type.IsSealed)
                    lines.Add(Name(type) + ".protected " + Member(member));
        }

        lines.Sort(StringComparer.Ordinal);
        return string.Join("\n", lines) + "\n";
    }

    private static string Kind(Type type) =>
        type.IsEnum ? "enum" : type.IsInterface ? "interface" : type.IsValueType ? "struct"
        : typeof(Delegate).IsAssignableFrom(type) ? "delegate"
        : (type.IsAbstract && type.IsSealed ? "static class" : type.IsAbstract ? "abstract class" : type.IsSealed ? "sealed class" : "class");

    private static string Bases(Type type)
    {
        var bases = new List<string>();
        if (type.BaseType is { } b && b != typeof(object) && b != typeof(ValueType) && b != typeof(Enum) && b != typeof(MulticastDelegate))
            bases.Add(Name(b));
        bases.AddRange(type.GetInterfaces().Where(i => i.IsPublic).Select(Name).Order(StringComparer.Ordinal));
        return bases.Count == 0 ? "" : " : " + string.Join(", ", bases);
    }

    private static string? Member(MemberInfo member) => member switch
    {
        ConstructorInfo c => $"ctor({Parameters(c)})",
        MethodInfo { IsSpecialName: true } => null, // property and event accessors
        MethodInfo m => $"{(m.IsStatic ? "static " : "")}{(m.IsAbstract ? "abstract " : m.IsVirtual && !m.IsFinal && m.GetBaseDefinition() == m ? "virtual " : "")}{m.Name}{Generics(m)}({Parameters(m)}) -> {Name(m.ReturnType)}",
        PropertyInfo p => $"{p.Name} : {Name(p.PropertyType)} {{{(p.GetMethod?.IsPublic == true ? " get;" : "")}{(p.SetMethod?.IsPublic == true ? (p.SetMethod.ReturnParameter.GetRequiredCustomModifiers().Any(t => t.Name == "IsExternalInit") ? " init;" : " set;") : "")} }}",
        FieldInfo { IsSpecialName: true } => null, // an enum's value__
        FieldInfo f => $"{(f.IsLiteral ? "const " : f.IsStatic ? "static " : "")}{(f.IsInitOnly ? "readonly " : "")}{f.Name} : {Name(f.FieldType)}",
        EventInfo e => $"event {e.Name} : {Name(e.EventHandlerType!)}",
        Type nested => null, // listed as its own type
        _ => member.Name,
    };

    private static string Generics(MethodInfo method) =>
        method.IsGenericMethod ? "<" + string.Join(", ", method.GetGenericArguments().Select(a => a.Name)) + ">" : "";

    private static string Parameters(MethodBase method) => string.Join(", ", method.GetParameters().Select(p =>
        (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : "") + Name(p.ParameterType) + " " + p.Name
        + (p.HasDefaultValue ? " = " + Default(p.DefaultValue) : "")));

    // Reflection gives the raw default. Format it with the invariant culture so the
    // file is the same on every machine (a comma decimal separator made this test
    // fail on en-DE for float defaults such as 0.6f and float.MinValue).
    private static string Default(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null",
    };

    private static string Name(Type type)
    {
        if (type.IsByRef) return Name(type.GetElementType()!);
        if (type.IsArray) return Name(type.GetElementType()!) + "[]";
        if (type.IsGenericParameter) return type.Name;
        var name = new StringBuilder(type.IsNested ? Name(type.DeclaringType!) + "." : type.Namespace is null ? "" : type.Namespace + ".");
        var plain = type.Name;
        var tick = plain.IndexOf('`');
        name.Append(tick < 0 ? plain : plain[..tick]);
        var own = type.GetGenericArguments().Skip(type.IsNested ? type.DeclaringType!.GetGenericArguments().Length : 0).ToList();
        if (own.Count > 0) name.Append('<').Append(string.Join(", ", own.Select(Name))).Append('>');
        return name.ToString();
    }
}
