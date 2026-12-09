using System.Reflection;
using System.Reflection.Emit;

namespace Laniakea.Tests;

/// <summary>
/// The rule: Laniakea UI's own controls use only what any developer can use.
/// Every method of every public built-in control is read as IL, and each
/// member it calls or reads must be public (or the control's own).
/// </summary>
public class PublicLayerTests
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    [Fact]
    public void Built_in_controls_use_only_the_public_api()
    {
        var controls = typeof(LaniakeaMenu).Assembly.GetExportedTypes()
            .Where(type => typeof(Control).IsAssignableFrom(type) && !type.IsAbstract);
        var found = new SortedSet<string>();
        foreach (var control in controls)
            foreach (var used in InternalsUsedBy(control))
                found.Add($"{control.Name} uses {used}");

        Assert.True(found.Count == 0, "Make these public (or stop using them):\n" + string.Join("\n", found));
    }

    internal static IEnumerable<string> InternalsUsedBy(Type control)
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var owned = new HashSet<Type> { control };
        owned.UnionWith(control.GetNestedTypes(All));
        // Lambdas and local functions live in compiler-made nested types; follow them.
        var methods = owned.SelectMany(type => type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)));
        foreach (var method in methods)
        {
            if (method.GetMethodBody()?.GetILAsByteArray() is not { } il) continue;
            foreach (var member in Members(method, il))
            {
                if (member.DeclaringType is { } declaring && (Owns(owned, declaring) || declaring.Name.StartsWith('<')))
                    continue;
                if (member.DeclaringType?.Assembly != control.Assembly) continue;
                if (!IsPublic(member)) yield return $"{member.DeclaringType!.Name}.{member.Name}";
            }
        }
    }

    private static bool Owns(HashSet<Type> owned, Type type)
    {
        for (var t = type; t is not null; t = t.DeclaringType)
            if (owned.Contains(t.IsGenericType ? t.GetGenericTypeDefinition() : t)) return true;
        return false;
    }

    private static bool IsPublic(MemberInfo member)
    {
        var type = member as Type ?? member.DeclaringType!;
        if (type.IsGenericType) type = type.GetGenericTypeDefinition();
        if (!type.IsVisible) return false;
        return member switch
        {
            MethodBase m => m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly,
            FieldInfo f => f.IsPublic || f.IsFamily,
            Type t => t.IsVisible,
            _ => true,
        };
    }

    private static IEnumerable<MemberInfo> Members(MethodBase method, byte[] il)
    {
        var module = method.Module;
        var typeArgs = method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null;
        var methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        for (var i = 0; i < il.Length;)
        {
            OpCode code;
            if (il[i] == 0xFE) { code = OpCodesByValue[(short)(0xFE00 | il[i + 1])]; i += 2; }
            else { code = OpCodesByValue[il[i]]; i += 1; }

            switch (code.OperandType)
            {
                case OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok or OperandType.InlineType:
                    var token = BitConverter.ToInt32(il, i);
                    MemberInfo? member = null;
                    try { member = module.ResolveMember(token, typeArgs, methodArgs); } catch (ArgumentException) { }
                    if (member is not null) yield return member;
                    i += 4;
                    break;
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar: i += 1; break;
                case OperandType.InlineVar: i += 2; break;
                case OperandType.InlineI8 or OperandType.InlineR: i += 8; break;
                case OperandType.InlineSwitch: i += 4 + BitConverter.ToInt32(il, i) * 4; break;
                default: i += 4; break;
            }
        }
    }
}
