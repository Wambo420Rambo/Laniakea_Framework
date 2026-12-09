using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Laniakea.Model;

/// <summary>
/// The members of each settings class: the source generator's, registered at
/// start-up and built on first use, or else read once by reflection (not in
/// trimmed or Native AOT apps, see <see cref="Fallback"/>).
/// </summary>
internal static class Shapes
{
    private static readonly ConcurrentDictionary<Type, ClassShape> Generated = new();
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<SettingsMember>> Reflected = new();

    // The class flags the generator passes: a public parameterless constructor; JSON left to reflection.
    internal const int PublicConstructor = 1;
    internal const int JsonAttributes = 2;

    /// <summary>A generated class: its flags, constructors and (built on first use) members.</summary>
    internal sealed class ClassShape(int flags, Func<object>? create, Func<IReadOnlyList<SettingsMember>> members)
    {
        public int Flags => flags;
        public Func<object>? Create => create;
        public Lazy<IReadOnlyList<SettingsMember>> Members { get; } = new(members);

        /// <summary>The one public constructor with parameters System.Text.Json would use (records), if any.</summary>
        public ShapeConstructor? Constructor { get; set; }
    }

    /// <summary>A constructor with parameters: its call and its parameters (name, type, default).</summary>
    internal sealed record ShapeConstructor(Func<object?[], object> Create, string[] Names, Type[] Types, object?[] Defaults, bool[] HasDefaults);

    public static void Register(Type type, int flags, Func<object>? create, Func<IReadOnlyList<SettingsMember>> members) =>
        Generated[type] = new ClassShape(flags, create, members);

    public static void Register(Type type, ShapeConstructor constructor)
    {
        if (Generated.TryGetValue(type, out var shape)) shape.Constructor = constructor;
    }

    /// <summary>The generator's description of <paramref name="type"/>, if it has one.</summary>
    public static ClassShape? Class(Type type) => Generated.TryGetValue(type, out var shape) ? shape : null;

    public static bool IsGenerated(Type type) => Generated.ContainsKey(type);

    /// <summary>A new <paramref name="type"/> from its parameterless constructor: the generated one, else reflection.</summary>
    public static object Create(Type type)
    {
        if (Generated.TryGetValue(type, out var shape) && shape.Create is { } create) return create();
        if (!Fallback.Allowed) throw Fallback.Missing($"{type.Name} has no generated parameterless constructor", Fix);
        return ReflectCreate(type);
    }

    /// <summary>True when <paramref name="type"/> can be made with <see cref="Create"/>.</summary>
    public static bool CanCreate(Type type)
    {
        if (Generated.TryGetValue(type, out var shape)) return shape.Create is not null;
        return Fallback.Allowed && ReflectCanCreate(type);
    }

    /// <summary>Every field, property and method of <paramref name="type"/>, base classes first.</summary>
    public static IReadOnlyList<SettingsMember> Of(Type type)
    {
        if (Generated.TryGetValue(type, out var shape))
        {
            try
            {
                return shape.Members.Value;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // The generated list builds every member's attributes: one that throws in its constructor lands here.
                throw new InvalidOperationException($"{type.Name}: creating the attributes of its members failed: {error.Message}", error);
            }
        }

        if (Reflected.TryGetValue(type, out var members)) return members;
        if (!Fallback.Allowed) throw Fallback.Missing($"{type.Name} has no generated description", Fix);
        return Reflected.GetOrAdd(type, Reflect(type));
    }

    private const string Fix =
        "Make the class public or internal (not private or nested in a private class), not generic itself and not a struct, and build with the Laniakea package (its source generator).";

    /// <summary>The classes read by reflection so far (tests: a Native AOT app must have none of its own).</summary>
    internal static IEnumerable<Type> ReflectedTypes => Reflected.Keys;

    /// <summary>The reflection shape even when a generated one exists (the parity test; not cached).</summary>
    [RequiresUnreferencedCode(Fallback.Reason)]
    internal static IReadOnlyList<SettingsMember> ReflectedOf(Type type) => Reflect(type);

    /// <summary>The most derived member called <paramref name="name"/> that <paramref name="fits"/>.</summary>
    public static SettingsMember? Find(Type type, string name, Func<SettingsMember, bool> fits)
    {
        var members = Of(type);
        for (var i = members.Count - 1; i >= 0; i--)
            if (members[i].Name == name && fits(members[i])) return members[i];
        return null;
    }

    [RequiresUnreferencedCode(Fallback.Reason)]
    private static object ReflectCreate(Type type) => Activator.CreateInstance(type)!;

    [RequiresUnreferencedCode(Fallback.Reason)]
    private static bool ReflectCanCreate(Type type) =>
        !type.IsAbstract && (type.IsValueType || type.GetConstructor(Type.EmptyTypes) is not null);

    [RequiresUnreferencedCode(Fallback.Reason)]
    private static IReadOnlyList<SettingsMember> Reflect(Type type)
    {
        var hierarchy = new List<Type>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
            hierarchy.Insert(0, t);

        const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        return hierarchy.SelectMany(declaring => declaring.GetFields(Declared).Cast<MemberInfo>()
                .Concat(declaring.GetProperties(Declared))
                .Concat(declaring.GetMethods(Declared).Where(method => !method.IsSpecialName)))
            .Where(member => !member.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Select(member => (SettingsMember)new ReflectedMember(member))
            .ToList();
    }
}
