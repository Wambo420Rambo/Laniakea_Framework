using System.ComponentModel;
using Laniakea.Model;

namespace Laniakea.Generated;

/// <summary>
/// One member of a settings class, written by Laniakea UI's source generator at
/// compile time. Not for hand-written code: the generator emits these so the
/// menu needs no reflection to read your settings class (trimming and Native AOT).
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ShapeMember
{
    internal ShapeMember(SettingsMember member) => Member = member;

    internal SettingsMember Member { get; }

    // The flags argument: 1 public, 2 static, 4 a readonly field, 8 a public getter, 16 a public setter, 32 required.
    internal const int Public = 1;
    internal const int Static = 2;
    internal const int ReadOnly = 4;
    internal const int PublicGet = 8;
    internal const int PublicSet = 16;
    internal const int Required = 32;
    // Other<TOwner> can carry a selector alias for the preceding property.
    // Reserved in the existing generated wire format so old generated code and
    // the public factory signatures remain unchanged.
    internal const int SelectorAlias = 64;
    internal const int VirtualProperty = 128;
    internal Type? AliasOwner { get; private init; }

    /// <summary>A field or property: <paramref name="get"/> null when it can't be read, <paramref name="set"/> null when it can't be written.</summary>
    public static ShapeMember Value<TOwner, TValue>(string name, bool isField, int flags, Attribute[] attributes,
        Func<TOwner, TValue>? get, Action<TOwner, TValue>? set) =>
        new(new GeneratedValue<TOwner, TValue>(name, isField ? MemberKind.Field : MemberKind.Property, flags, attributes, get, set));

    /// <summary>A method with no parameters; <paramref name="call"/> returns its result (null for void).</summary>
    public static ShapeMember Method<TOwner>(string name, int flags, Attribute[] attributes, Type returnType, Func<TOwner, object?> call) =>
        new(new GeneratedMethod<TOwner>(name, flags, attributes, returnType, [], (owner, _) => call(owner)));

    /// <summary>A method with one parameter.</summary>
    public static ShapeMember Method<TOwner, TArgument>(string name, int flags, Attribute[] attributes, Type returnType, Func<TOwner, TArgument, object?> call) =>
        new(new GeneratedMethod<TOwner>(name, flags, attributes, returnType, [typeof(TArgument)], (owner, argument) => call(owner, (TArgument)argument!)));

    /// <summary>A method the menu can't call (more parameters): listed so start-up errors can name it.</summary>
    public static ShapeMember Other<TOwner>(string name, int flags, Attribute[] attributes, Type returnType, Type[] parameters) =>
        new(new GeneratedMethod<TOwner>(name, flags, attributes, returnType, parameters, null))
        {
            AliasOwner = flags == SelectorAlias ? returnType : null,
        };
}

/// <summary>Where generated code registers the members of each settings class.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class LaniakeaShapes
{
    /// <summary>
    /// The members of <typeparamref name="T"/>, declared in it and its base classes,
    /// made on first use (an attribute that throws then shows as a normal start-up
    /// error); <paramref name="create"/> its parameterless constructor (null when it has none).
    /// <paramref name="flags"/>: 1 the constructor is public, 2 its JSON is left to reflection.
    /// </summary>
    public static void Add<T>(int flags, Func<T>? create, Func<ShapeMember[]> members) where T : class
    {
        ArgumentNullException.ThrowIfNull(members);
        TypeOps.Add<T>();
        Shapes.Register(typeof(T), flags, create is null ? null : () => create(), () => Materialize(members()));
    }

    private static SettingsMember[] Materialize(ShapeMember[] descriptors)
    {
        List<SettingsMember> members = new(descriptors.Length);
        foreach (var descriptor in descriptors)
        {
            var member = descriptor.Member;
            if (descriptor.AliasOwner is not { } alias)
                members.Add(member);
            else if (members.Count > 0 && members[^1] is { Kind: MemberKind.Property } property
                && property.Name == member.Name && property.DeclaringType == member.DeclaringType)
                property.AddSelectorAlias(alias);
        }
        return [.. members];
    }

    /// <summary>
    /// The one public constructor with parameters of <paramref name="type"/> (a
    /// positional record), which JSON reads it through: <paramref name="create"/>
    /// takes the arguments in order; a parameter without a default has
    /// <see cref="DBNull.Value"/> in <paramref name="defaults"/>.
    /// </summary>
    public static void Constructor(Type type, Func<object?[], object> create, string[] names, Type[] types, object?[] defaults)
    {
        ArgumentNullException.ThrowIfNull(type);
        Shapes.Register(type, new Shapes.ShapeConstructor(create, names, types,
            [.. defaults.Select(value => value is DBNull ? null : value)], [.. defaults.Select(value => value is not DBNull)]));
    }

    /// <summary>
    /// A collection or nullable type a settings class uses: <c>List&lt;TItem&gt;</c>,
    /// <c>TItem[]</c>, <c>Queue&lt;TItem&gt;</c>, <c>HashSet&lt;TItem&gt;</c>, a collection interface of
    /// <c>TItem</c>, or <c>TItem?</c> (others are ignored).
    /// </summary>
    public static void Items<TCollection, TItem>()
    {
        var type = typeof(TCollection);
        if (type == typeof(List<TItem>)) TypeOps.Add(new ListOps<TItem>(), typeof(TItem));
        else if (type == typeof(TItem[])) TypeOps.Add(new ArrayOps<TItem>());
        else if (type == typeof(Queue<TItem>)) TypeOps.Add(new QueueOps<TItem>());
        else if (type == typeof(HashSet<TItem>)) TypeOps.Add(new SetOps<TItem>());
        else if (InterfaceOps<TCollection, TItem>.Fits(type)) TypeOps.Add(new InterfaceOps<TCollection, TItem>());
        else if (Nullable.GetUnderlyingType(type) == typeof(TItem)) TypeOps.Add(new NullableOps<TCollection, TItem>());
    }

    /// <summary>A dictionary type a settings class uses: <c>Dictionary</c>, <c>IDictionary</c> or <c>IReadOnlyDictionary&lt;TKey, TValue&gt;</c>.</summary>
    public static void Map<TKey, TValue>() where TKey : notnull => DictionaryOps<TKey, TValue>.Register();
}
