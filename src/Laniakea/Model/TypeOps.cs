using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Laniakea.Model;

/// <summary>
/// Typed work on a value type the menu only knows as a <see cref="System.Type"/>
/// (a member's type): its change slot, its hidden control, its label text,
/// its JSON and its bridge text. Each type a generated shape uses registers
/// one at start-up, made by compiled code; any other is made once by
/// reflection (the fallback for apps built without the source generator).
/// </summary>
internal abstract class TypeOps
{
    private static readonly ConcurrentDictionary<Type, TypeOps> Known = new();
    private static readonly ConcurrentDictionary<Type, TypeOps> Lists = new();
    private static readonly ConcurrentDictionary<Type, TypeOps> Reflected = new();

    /// <summary>Registers <typeparamref name="T"/> unless a richer one (a collection's) is there.</summary>
    public static void Add<T>() => Known.TryAdd(typeof(T), TypeOps<T>.Shared);

    /// <summary>Registers a collection's operations (they replace the plain ones).</summary>
    public static void Add(TypeOps ops, Type? listItem = null)
    {
        Known[ops.Type] = ops;
        if (listItem is not null) Lists[listItem] = ops;
    }

    /// <summary>The operations for <paramref name="type"/>: registered, else made by reflection.</summary>
    public static TypeOps For(Type type)
    {
        if (Known.TryGetValue(type, out var ops) || Reflected.TryGetValue(type, out ops)) return ops;
        if (!Fallback.Allowed) throw Missing(type);
        return Reflected.GetOrAdd(type, Reflect(type));
    }

    /// <summary>The types whose operations had to be made by reflection (tests: a Native AOT app must have none).</summary>
    internal static IEnumerable<Type> ReflectedTypes => Reflected.Keys;

    /// <summary>Only the registered operations (the JSON resolver: anything else goes to System.Text.Json's reflection).</summary>
    public static TypeOps? Registered(Type type) => Known.TryGetValue(type, out var ops) ? ops : null;

    /// <summary>The operations for <c>List&lt;<paramref name="item"/>&gt;</c> (never the plain ones a List type may also have).</summary>
    public static TypeOps ListOf(Type item)
    {
        if (Lists.TryGetValue(item, out var ops)) return ops;
        if (!Fallback.Allowed) throw Missing(item);
        var list = MakeGeneric(typeof(List<>), item);
        return Reflected.TryGetValue(list, out ops) ? ops : Reflected.GetOrAdd(list, Reflect(list));
    }

    private static NotSupportedException Missing(Type type) => Fallback.Missing(
        $"{TypeNames.Friendly(type)} has no code made at compile time",
        "Use it as the type of a field or property with a Laniakea UI attribute in a settings class (or in menu.Saved), and build with the Laniakea package (its source generator).");

    public abstract Type Type { get; }

    /// <summary>A list, array or dictionary: written as JSON on the bridge.</summary>
    public virtual bool IsCollection => false;

    public abstract ChangeSlot Slot(MemberBinding member);
    public abstract Control SavedOnly();
    public abstract Func<MemberBinding, string> Label(string? format);
    public abstract Control EnumDropdown(IReadOnlyList<string> options, bool flags);

    /// <summary>The editable list control; null unless this is a <c>List&lt;T&gt;</c>.</summary>
    public virtual Control? ListControl(string? titleFrom, int max) => null;

    /// <summary>System.Text.Json metadata made without reflection, or null to leave the type to reflection.</summary>
    public abstract JsonTypeInfo? Json(JsonSerializerOptions options);

    /// <summary>The enum-by-name converter, for an enum type (System.Text.Json's reflection path uses it).</summary>
    public abstract System.Text.Json.Serialization.JsonConverter? EnumConverter();

    /// <summary>The bridge's text for a value of this type, read back.</summary>
    public abstract bool TryParse(string text, out object? value);

    [RequiresUnreferencedCode(Fallback.Reason)]
    [RequiresDynamicCode(Fallback.Reason)]
    private static TypeOps Reflect(Type type)
    {
        Type ops;
        var arguments = type.IsGenericType ? type.GetGenericArguments() : [];
        if (type.IsArray && type.GetArrayRank() == 1) ops = MakeGeneric(typeof(ArrayOps<>), type.GetElementType()!);
        else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) ops = MakeGeneric(typeof(ListOps<>), arguments[0]);
        else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            ops = typeof(DictionaryOps<,>).MakeGenericType(arguments);
        else ops = MakeGeneric(typeof(TypeOps<>), type);
        return (TypeOps)Activator.CreateInstance(ops, nonPublic: true)!;
    }

    [RequiresUnreferencedCode(Fallback.Reason)]
    [RequiresDynamicCode(Fallback.Reason)]
    private static Type MakeGeneric(Type definition, Type argument) => definition.MakeGenericType(argument);
}
