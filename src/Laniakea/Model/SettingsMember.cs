using System.Reflection;

namespace Laniakea.Model;

internal enum MemberKind { Field, Property, Method }

/// <summary>
/// One field, property or method of a settings class, as the menu sees it:
/// its attributes, its type and how to read, write or call it. Comes from the
/// source generator (<see cref="Generated.ShapeMember"/>) when the app was built
/// with it, else from reflection (<see cref="ReflectedMember"/>).
/// </summary>
internal abstract class SettingsMember : ICustomAttributeProvider
{
    object[] ICustomAttributeProvider.GetCustomAttributes(bool inherit) => [.. Attributes];
    object[] ICustomAttributeProvider.GetCustomAttributes(Type attributeType, bool inherit) =>
        [.. Attributes.Where(attributeType.IsInstanceOfType)];
    bool ICustomAttributeProvider.IsDefined(Type attributeType, bool inherit) => Attributes.Any(attributeType.IsInstanceOfType);

    public abstract string Name { get; }
    public abstract Type DeclaringType { get; }
    public abstract MemberKind Kind { get; }

    private HashSet<Type>? _selectorAliases;
    internal void AddSelectorAlias(Type owner) => (_selectorAliases ??= []).Add(owner);
    internal virtual bool MatchesSelectorAlias(PropertyInfo selected, Type targetType, bool variant)
    {
        if (_selectorAliases is null || selected.DeclaringType is not { } owner) return false;
        if (variant) owner = PropertySelector.VariantContract(owner, targetType);
        return owner is not null && _selectorAliases.Contains(owner);
    }

    /// <summary>Field or property type; a method's return type.</summary>
    public abstract Type ValueType { get; }

    public abstract bool IsPublic { get; }
    public abstract bool IsStatic { get; }
    public abstract bool CanRead { get; }
    public abstract bool CanWrite { get; }
    public abstract bool IsInitOnly { get; }
    public virtual bool IsVirtualProperty => false;

    /// <summary>A public field, or a property with a public getter (what JSON writes).</summary>
    public virtual bool PublicGet => IsPublic;

    /// <summary>A public field, or a property with a public setter (what JSON reads).</summary>
    public virtual bool PublicSet => IsPublic;

    /// <summary>A method's parameter types; empty for fields and properties.</summary>
    public abstract IReadOnlyList<Type> Parameters { get; }

    public abstract IReadOnlyList<Attribute> Attributes { get; }

    /// <summary>Like <see cref="CustomAttributeExtensions.GetCustomAttribute{T}(MemberInfo)"/>: one, or null; two throw.</summary>
    public T? Attribute<T>() where T : Attribute
    {
        T? found = null;
        foreach (var attribute in Attributes)
        {
            if (attribute is not T match) continue;
            if (found is not null) throw new AmbiguousMatchException($"{Name} has more than one {typeof(T).Name}.");
            found = match;
        }

        return found;
    }

    public bool Has<T>() where T : Attribute => Attributes.Any(attribute => attribute is T);

    public abstract object? GetValue(object? target);
    public abstract void SetValue(object? target, object? value);

    /// <summary>Typed read without boxing. <typeparamref name="T"/> must be <see cref="ValueType"/>.</summary>
    public abstract Func<object, T> Getter<T>();

    /// <summary>Typed write without boxing. <typeparamref name="T"/> must be <see cref="ValueType"/>.</summary>
    public abstract Action<object, T> Setter<T>();

    /// <summary>System.Text.Json metadata for this field or property, made without reflection; null when only reflection can.</summary>
    public virtual System.Text.Json.Serialization.Metadata.JsonPropertyInfo? JsonProperty(System.Text.Json.JsonSerializerOptions options,
        string? jsonName, System.Text.Json.Serialization.JsonIgnoreCondition? ignore, bool write) => null;

    /// <summary>True when this method can be called through a descriptor with an ordinary value.</summary>
    public virtual bool CanCall => false;

    /// <summary>Calls a method with no parameter or one (<paramref name="argument"/>). Exceptions come out unwrapped.</summary>
    public abstract object? Call(object? target, object? argument = null);
}
