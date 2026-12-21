using System.Reflection;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>
/// The bridge reads a member with a <c>[JsonPropertyName]</c> under its own name too: a game
/// from before 1.6 writes member names. It is read only; the bridge writes the JSON name.
/// </summary>
internal static class BridgeAliases
{
    public static void Add(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object) return;
        var names = new HashSet<string>(info.Properties.Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
        List<string>? required = null;
        // Which required members an object being read got, under either name (one table per type).
        ConditionalWeakTable<object, HashSet<string>>? seen = null;
        foreach (var property in info.Properties.ToList())
        {
            var name = property.AttributeProvider switch
            {
                SettingsMember generated => generated.Name,
                MemberInfo reflected => reflected.Name,
                _ => null,
            };
            if (property.Set is not { } set || name is null ||
                string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase) || !names.Add(name))
                continue;
            var alias = property.AttributeProvider is SettingsMember member
                ? member.JsonProperty(info.Options, name, null, write: true)
                : Fallback.Allowed ? ReflectedAlias(info, property, name) : null;
            if (alias is null) continue;
            if (property.IsRequired)
            {
                // C# required: either name satisfies it. System.Text.Json would only count
                // the JSON name, so the check moves to OnDeserialized below.
                var key = property.Name;
                var original = set;
                var table = seen ??= new ConditionalWeakTable<object, HashSet<string>>();
                property.IsRequired = false;
                set = (target, value) => { lock (table) table.GetOrCreateValue(target).Add(key); original(target, value); };
                property.Set = set;
                (required ??= []).Add(key);
            }
            alias.Set = set;
            alias.Get = null; // never written: the JSON name is
            alias.IsRequired = false;
            alias.CustomConverter = property.CustomConverter;
            alias.NumberHandling = property.NumberHandling;
            info.Properties.Add(alias);
        }

        if (required is not null) RequireEither(info, required, seen!);
    }

    private static void RequireEither(JsonTypeInfo info, List<string> required, ConditionalWeakTable<object, HashSet<string>> seen)
    {
        // Each read makes a new object, so its entry starts empty (also when a constructor
        // with parameters creates it after the members were read).
        var finished = info.OnDeserialized;
        info.OnDeserialized = target =>
        {
            HashSet<string> got;
            lock (seen)
            {
                got = seen.TryGetValue(target, out var found) ? found : [];
                seen.Remove(target);
            }
            var missing = required.Where(name => !got.Contains(name)).ToList();
            if (missing.Count > 0)
                throw new JsonException($"JSON deserialization for type '{info.Type}' was missing required properties including: {string.Join(", ", missing.Select(name => $"'{name}'"))}.");
            finished?.Invoke(target);
        };
    }

    [RequiresUnreferencedCode(Fallback.Reason)]
    [RequiresDynamicCode(Fallback.Reason)]
    private static JsonPropertyInfo ReflectedAlias(JsonTypeInfo info, JsonPropertyInfo property, string name) =>
        info.CreateJsonPropertyInfo(property.PropertyType, name);
}
