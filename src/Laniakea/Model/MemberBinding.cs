namespace Laniakea.Model;

/// <summary>Reads and writes one field or property of the settings object, or calls one of its methods.</summary>
internal sealed class MemberBinding
{
    private readonly object _target;
    private readonly SettingsMember _member;
    private readonly MemberBinding? _owner;
    private readonly string _prefix;

    /// <param name="target">The object the member belongs to.</param>
    /// <param name="member">The field, property or method.</param>
    /// <param name="owner">For a member of a nested settings object: the member that holds that object (for Reset and snapshots).</param>
    /// <param name="prefix">For a nested settings object: "Aim." in front of the name and saved name.</param>
    public MemberBinding(object target, SettingsMember member, MemberBinding? owner = null, string prefix = "")
    {
        _target = target;
        _member = member;
        _owner = owner;
        _prefix = prefix;
        Name = prefix + member.Name;
        SavedName = prefix + (member.Attribute<SavedAsAttribute>()?.Name ?? member.Name);
        Shared = !member.Has<NotSharedAttribute>();
        Persisted = !member.Has<NotSavedAttribute>();
        Type = member.Kind == MemberKind.Method ? typeof(void) : member.ValueType;
    }

    /// <summary>The same, for a member found by reflection (tests).</summary>
    public MemberBinding(object target, System.Reflection.MemberInfo member, MemberBinding? owner = null, string prefix = "")
        : this(target, new ReflectedMember(member), owner, prefix)
    {
    }

    public string Name { get; }

    /// <summary>
    /// The object the member belongs to (the settings, or a nested settings object).
    /// For a nested object it is read through its owner each time, so replacing
    /// <c>settings.Aim = new()</c> moves the rows to the new object.
    /// </summary>
    internal object? TargetOrNull => _owner is null ? _target : _owner.Inner();

    public object Target => TargetOrNull
        ?? throw new InvalidOperationException($"{Name}: its nested settings object is null. Set {(_owner?.Name ?? "the card")} to an instance.");

    // The nested object this member holds, through a getter of its own (no boxing: it is a class).
    private Func<object, object?>? _inner;
    private object? Inner() => TargetOrNull is { } target
        ? (_inner ??= _member.Getter<object?>())(target) : null;

    /// <summary>The key in the settings file and configs: <see cref="SavedAsAttribute"/>, or the member's name.</summary>
    public string SavedName { get; }

    /// <summary>Goes into config codes (no <see cref="NotSharedAttribute"/>).</summary>
    public bool Shared { get; }

    /// <summary>Goes into the settings file and configs at all (no <see cref="NotSavedAttribute"/>).</summary>
    public bool Persisted { get; }

    /// <summary>The value type; <c>void</c> for a method.</summary>
    public Type Type { get; }

    public bool IsMethod => _member.Kind == MemberKind.Method;

    internal SettingsMember Declaration => _member;

    // Compare the leaf and its owners against the expression metadata, without
    // rediscovering the generated member or its accessors through reflection.
    internal bool Matches(IReadOnlyList<System.Reflection.MemberInfo> members, bool aliases = false, bool variants = false, int index = 0)
    {
        var selected = members[index];
        var same = selected.Name == _member.Name && selected.DeclaringType == _member.DeclaringType &&
            (selected is System.Reflection.FieldInfo && _member.Kind == MemberKind.Field ||
             selected is System.Reflection.PropertyInfo && _member.Kind == MemberKind.Property);
        if (!same && !(aliases && selected is System.Reflection.PropertyInfo property && _member.Kind == MemberKind.Property
            && selected.Name == _member.Name && (_member.MatchesSelectorAlias(property, _target.GetType(), variant: false) ||
                variants && _member.MatchesSelectorAlias(property, _target.GetType(), variant: true))))
            return false;

        return index + 1 == members.Count ? _owner is null : _owner?.Matches(members, aliases, variants, index + 1) == true;
    }

    /// <summary>Why this member can't be edited, or null if it can.</summary>
    public string? Problem =>
        _member.IsInitOnly ? "is readonly"
        : _member.Kind == MemberKind.Property && !_member.CanRead ? "has no getter"
        : _member.Kind == MemberKind.Property && !_member.CanWrite ? "has no setter"
        : ReadProblem;

    /// <summary>Why this member can't even be read (or called), or null.</summary>
    public string? ReadProblem =>
        _member.Kind == MemberKind.Property && !_member.CanRead ? "has no getter"
        : IsMethod && _member.Parameters.Count > 0 ? "must take no parameters"
        : IsMethod && !_member.CanCall ? "must be an invokable non-generic method"
        : null;

    /// <summary>The same member's value on another object of the same class (for Reset).</summary>
    public object? GetFrom(object other)
    {
        var target = _owner is null ? other : _owner.GetFrom(other)!;
        return _member.GetValue(target);
    }

    /// <summary>The object the binding starts from: the settings object, or a list item for an item's row.</summary>
    internal object? RootOrNull => _owner is null ? _target : _owner.RootOrNull;

    /// <summary>
    /// The JSON path from the root to this member, using each member's JSON name.
    /// </summary>
    internal string[] JsonPath => [.. _owner?.JsonPath ?? [],
        _member.Attribute<System.Text.Json.Serialization.JsonPropertyNameAttribute>()?.Name ?? _member.Name];

    /// <summary>The same member on another object of the same class (for snapshots).</summary>
    public MemberBinding For(object other)
    {
        var owner = _owner?.For(other);
        var target = _owner is null
            ? other
            : owner!.Get() ?? throw new InvalidOperationException(
                $"{Name}: its nested settings object is null, so it can't be copied.");
        return new(target, _member, owner, _prefix);
    }

    // Reuse the generated accessor for scalar copies, including nested cards.
    internal void CopyValueTo<T>(object root)
    {
        var target = _owner is null ? root : _owner.GetFrom(root)
            ?? throw new InvalidOperationException($"{Name}: its nested settings object is null, so it can't be copied.");
        ((Action<object, T>)(_setter ??= _member.Setter<T>()))(target, Get<T>());
    }

    public object? Get() => _member.GetValue(Target);

    // Typed accessors, made on first use: reading and writing through them
    // doesn't box, so drawing a row every frame allocates nothing.
    private Delegate? _getter;
    private Delegate? _setter;

    /// <summary>The value without boxing. <typeparamref name="T"/> must be the member's type.</summary>
    public T Get<T>() => ((Func<object, T>)(_getter ??= _member.Getter<T>()))(Target);

    /// <summary>Writes the value without boxing. <typeparamref name="T"/> must be the member's type.</summary>
    public void Set<T>(T value) => ((Action<object, T>)(_setter ??= _member.Setter<T>()))(Target, value);

    public void Set(object? value) => _member.SetValue(Target, value);

    /// <summary>Calls the method. Exceptions come out unwrapped.</summary>
    public void Invoke() => _member.Call(Target);

    /// <summary>A bool member of the same object, for <c>ShowIf</c> / <c>EnableIf</c>; <paramref name="owner"/> as for the constructor.</summary>
    public static MemberBinding? Find(object target, string name, MemberBinding? owner = null)
    {
        var member = Shapes.Find(target.GetType(), name,
            m => m.Kind != MemberKind.Method && m.IsPublic && !m.IsStatic);
        return member is null ? null : new MemberBinding(target, member, owner, owner is null ? "" : owner.Name + ".");
    }
}
