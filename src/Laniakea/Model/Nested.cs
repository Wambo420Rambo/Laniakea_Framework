namespace Laniakea.Model;

/// <summary>
/// A settings class inside a settings class: <c>[Section("Aim")] public AimSettings Aim = new();</c>
/// is a card with AimSettings' rows; with <c>[Page]</c> it is a page. Saved as "Aim.Fov".
/// </summary>
internal static class Nested
{
    private const int MaxDepth = 8;

    /// <summary>A [Page] or [Section] on a class-typed member with no control attribute.</summary>
    public static bool Holds(SettingsMember member)
    {
        if (!member.Has<PageAttribute>() && !member.Has<SectionAttribute>()) return false;
        var type = member.Kind == MemberKind.Method ? null : member.ValueType;
        return type is not null && type.IsClass && type != typeof(string);
    }

    /// <summary>The nested object and the binding that reaches it from its parent.</summary>
    public static (object Inner, MemberBinding Binding) Open(object settings, SettingsMember member, MemberBinding? owner, string prefix, int depth)
    {
        var where = $"{member.DeclaringType.Name}.{member.Name}";
        if (depth >= MaxDepth)
            throw new InvalidOperationException($"{where}: settings classes are nested more than {MaxDepth} deep. Is a class holding itself?");
        var binding = new MemberBinding(settings, member, owner, prefix);
        if (binding.ReadProblem is { } problem)
            throw new InvalidOperationException($"{where}: the member {problem}.");
        var inner = binding.Get()
            ?? throw new InvalidOperationException($"{where} is null. Give it a value, for example \"= new()\".");
        return (inner, binding);
    }
}
