using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Generated;

namespace Laniakea.Model;

/// <summary>A field or property from the source generator: typed delegates, no reflection.</summary>
internal sealed class GeneratedValue<TOwner, TValue>(string name, MemberKind kind, int flags, Attribute[] attributes,
    Func<TOwner, TValue>? get, Action<TOwner, TValue>? set) : SettingsMember
{
    // Every type a generated member has gets its typed operations (no MakeGenericType later).
    private readonly bool _registered = Register();

    private static bool Register()
    {
        TypeOps.Add<TValue>();
        return true;
    }

    public override string Name => name;
    public override Type DeclaringType => typeof(TOwner);
    public override MemberKind Kind => kind;
    public override Type ValueType => typeof(TValue);
    public override bool IsPublic => (flags & ShapeMember.Public) != 0;
    public override bool IsStatic => (flags & ShapeMember.Static) != 0;
    public override bool CanRead => get is not null;
    public override bool CanWrite => set is not null;
    public override bool IsInitOnly => (flags & ShapeMember.ReadOnly) != 0;
    public override bool IsVirtualProperty => (flags & ShapeMember.VirtualProperty) != 0;
    public override bool PublicGet => kind == MemberKind.Field ? IsPublic : (flags & ShapeMember.PublicGet) != 0;
    public override bool PublicSet => kind == MemberKind.Field ? IsPublic : (flags & ShapeMember.PublicSet) != 0;
    public override IReadOnlyList<Type> Parameters => [];
    public override IReadOnlyList<Attribute> Attributes => attributes;

    public override object? GetValue(object? target) => Read()((TOwner)target!);
    public override void SetValue(object? target, object? value) => Write()((TOwner)target!, (TValue)value!);

    public override Func<object, T> Getter<T>()
    {
        var read = Read();
        return (Func<object, T>)(object)new Func<object, TValue>(target => read((TOwner)target));
    }

    public override Action<object, T> Setter<T>()
    {
        var write = Write();
        return (Action<object, T>)(object)new Action<object, TValue>((target, value) => write((TOwner)target, value));
    }

    public override object? Call(object? target, object? argument = null) => throw new InvalidOperationException($"{name} is not a method.");

    public override JsonPropertyInfo? JsonProperty(JsonSerializerOptions options, string? jsonName, JsonIgnoreCondition? ignore, bool write)
    {
        var property = JsonMetadataServices.CreatePropertyInfo(options, new JsonPropertyInfoValues<TValue>
        {
            IsProperty = kind == MemberKind.Property,
            IsVirtual = IsVirtualProperty,
            IsPublic = true,
            DeclaringType = typeof(TOwner),
            PropertyName = name,
            JsonPropertyName = jsonName,
            IgnoreCondition = ignore,
            Getter = !PublicGet || get is null ? null : target => get((TOwner)target),
            Setter = write && set is not null ? (target, value) => set((TOwner)target, value!) : null,
        });
        property.IsRequired = (flags & ShapeMember.Required) != 0; // C# required: System.Text.Json insists on it too
        property.AttributeProvider = this; // JSON modifiers can use the generated member without reflection
        return property;
    }

    private Func<TOwner, TValue> Read() => get ?? throw new InvalidOperationException($"{name} has no getter.");
    private Action<TOwner, TValue> Write() => set ?? throw new InvalidOperationException($"{name} can't be written.");
}

/// <summary>A method from the source generator.</summary>
internal sealed class GeneratedMethod<TOwner>(string name, int flags, Attribute[] attributes, Type returnType, Type[] parameters,
    Func<TOwner, object?, object?>? call) : SettingsMember
{
    public override string Name => name;
    public override Type DeclaringType => typeof(TOwner);
    public override MemberKind Kind => MemberKind.Method;
    public override Type ValueType => returnType;
    public override bool IsPublic => (flags & ShapeMember.Public) != 0;
    public override bool IsStatic => (flags & ShapeMember.Static) != 0;
    public override bool CanRead => false;
    public override bool CanWrite => false;
    public override bool IsInitOnly => false;
    public override IReadOnlyList<Type> Parameters => parameters;
    public override IReadOnlyList<Attribute> Attributes => attributes;
    public override object? GetValue(object? target) => throw new InvalidOperationException($"{name} is a method.");
    public override void SetValue(object? target, object? value) => throw new InvalidOperationException($"{name} is a method.");
    public override Func<object, T> Getter<T>() => throw new InvalidOperationException($"{name} is a method.");
    public override Action<object, T> Setter<T>() => throw new InvalidOperationException($"{name} is a method.");

    public override bool CanCall => call is not null;

    public override object? Call(object? target, object? argument = null) =>
        (call ?? throw new InvalidOperationException($"{name} has no supported callable signature."))((TOwner)target!, argument);
}
