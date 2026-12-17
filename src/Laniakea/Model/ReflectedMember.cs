using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Laniakea.Model;

/// <summary>A <see cref="SettingsMember"/> read by reflection: the fallback when no generated shape exists.</summary>
internal sealed class ReflectedMember : SettingsMember
{
    private readonly MemberInfo _member;
    private readonly FieldInfo? _field;
    private readonly PropertyInfo? _property;
    private readonly MethodInfo? _method;
    private Attribute[]? _attributes;
    private Type[]? _parameters;

    public ReflectedMember(MemberInfo member)
    {
        _member = member;
        _field = member as FieldInfo;
        _property = member as PropertyInfo;
        _method = member as MethodInfo;
    }

    public override string Name => _member.Name;
    public override Type DeclaringType => _member.DeclaringType!;
    public override MemberKind Kind => _field is not null ? MemberKind.Field : _property is not null ? MemberKind.Property : MemberKind.Method;
    internal override bool MatchesSelectorAlias(PropertyInfo selected, Type targetType, bool variant) =>
        _property is not null && Fallback.Allowed && PropertySelector.Matches(selected, _property, targetType, variant);

    public override Type ValueType => _field?.FieldType ?? _property?.PropertyType ?? _method!.ReturnType;

    public override bool IsPublic => _member switch
    {
        FieldInfo f => f.IsPublic,
        PropertyInfo property => property.GetMethod?.IsPublic == true || property.SetMethod?.IsPublic == true,
        MethodInfo method => method.IsPublic,
        _ => true,
    };

    public override bool IsStatic => _member switch
    {
        FieldInfo f => f.IsStatic,
        PropertyInfo property => (property.GetMethod ?? property.SetMethod)?.IsStatic == true,
        MethodInfo method => method.IsStatic,
        _ => false,
    };

    public override bool PublicGet => _field?.IsPublic ?? _property?.GetMethod?.IsPublic == true;
    public override bool PublicSet => _field?.IsPublic ?? _property?.SetMethod?.IsPublic == true;
    public override bool CanRead => _field is not null || _property is { CanRead: true };
    public override bool CanWrite => _field is { IsInitOnly: false } || _property is { CanWrite: true };
    public override bool IsInitOnly => _field is { IsInitOnly: true };
    public override IReadOnlyList<Type> Parameters => _parameters ??= _method?.GetParameters().Select(p => p.ParameterType).ToArray() ?? [];
    public override IReadOnlyList<Attribute> Attributes => _attributes ??= _member.GetCustomAttributes(inherit: true).OfType<Attribute>().ToArray();

    public override object? GetValue(object? target) => _field is not null ? _field.GetValue(target) : _property!.GetValue(target);

    public override void SetValue(object? target, object? value)
    {
        if (_field is not null) _field.SetValue(target, value);
        else _property!.SetValue(target, value);
    }

    public override Func<object, T> Getter<T>() => Accessors.Getter<T>(_field, _property);
    public override Action<object, T> Setter<T>() => Accessors.Setter<T>(_field, _property);

    public override bool CanCall => _method is { ContainsGenericParameters: false } method
        && !Unsupported(method.ReturnType)
        && (Parameters.Count == 0 || (Parameters.Count == 1 && !Unsupported(Parameters[0])));

    private static bool Unsupported(Type type) => type.IsByRef || type.IsByRefLike || type.IsPointer || type.IsFunctionPointer;

    public override object? Call(object? target, object? argument = null)
    {
        try
        {
            return _method!.Invoke(target, _method.GetParameters().Length == 1 ? [argument] : null);
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            ExceptionDispatchInfo.Throw(error.InnerException);
            throw;
        }
    }
}
