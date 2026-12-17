using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>
/// System.Text.Json metadata for a class from its generated shape: what the
/// reflection serializer would write (public fields and properties, the most
/// derived class first, properties before fields), with the same names.
/// Init-only and required members and a record's constructor are copied too.
/// A class using System.Text.Json attributes other than <c>[JsonIgnore]</c>
/// and <c>[JsonPropertyName]</c> is left to reflection (the generator flags it).
/// </summary>
internal static class ShapeJson
{
#pragma warning disable CS8714 // T is a class here (checked below)
    public static JsonTypeInfo? Object<T>(JsonSerializerOptions options)
    {
        var type = typeof(T);
        if (type.IsValueType || Shapes.Class(type) is not { } shape || (shape.Flags & Shapes.JsonAttributes) != 0) return null;
        var parameterless = (shape.Flags & Shapes.PublicConstructor) != 0 && shape.Create is not null;
        if (!parameterless && shape.Constructor is null) return null; // System.Text.Json couldn't make it either
        if (Members(type) is not { } members) return null;
        JsonPropertyInfo[] Properties(JsonSerializerContext? _) => [.. members.Select(m => m.Member.JsonProperty(options, m.Name, m.Ignore, m.Write)!)];
        if (parameterless)
            return JsonMetadataServices.CreateObjectInfo(options, new JsonObjectInfoValues<T>
            {
                ObjectCreator = () => (T)shape.Create!(),
                PropertyMetadataInitializer = Properties,
            });

        var constructor = shape.Constructor!;
        var values = new JsonObjectInfoValues<T>
        {
            PropertyMetadataInitializer = Properties,
            ObjectWithParameterizedConstructorCreator = arguments => (T)constructor.Create(arguments),
            ConstructorParameterMetadataInitializer = () => [.. constructor.Names.Select((name, i) => new JsonParameterInfoValues
            {
                Name = name,
                ParameterType = constructor.Types[i],
                Position = i,
                HasDefaultValue = constructor.HasDefaults[i],
                DefaultValue = constructor.Defaults[i],
            })],
        };
        return JsonMetadataServices.CreateObjectInfo(options, values);
    }
#pragma warning restore CS8714

    private sealed record Entry(SettingsMember Member, string? Name, JsonIgnoreCondition? Ignore, bool Write);

    private static List<Entry>? Members(Type type)
    {
        var ordered = Shapes.Of(type)
            .Where(member => member.Kind != MemberKind.Method && !member.IsStatic)
            .OrderByDescending(member => Depth(member.DeclaringType))
            .ThenBy(member => member.Kind == MemberKind.Field ? 1 : 0);
        var entries = new List<Entry>();
        var ignored = new Dictionary<string, Type?>();
        foreach (var member in ordered)
        {
            var read = member.PublicGet && member.CanRead;
            var write = member.Kind == MemberKind.Field ? read && !member.IsInitOnly : member.PublicSet && member.CanWrite;
            if (!read && !write) continue;

            // The reflection resolver omits a virtual base property when the
            // derived slot is always ignored. The source metadata resolver
            // handles the other collisions by effective JSON name itself.
            if (member.IsVirtualProperty && ignored.GetValueOrDefault(member.Name) == member.ValueType) continue;
            string? name = null;
            JsonIgnoreCondition? ignore = null;
            foreach (var attribute in member.Attributes)
            {
                if (attribute.GetType().Namespace != "System.Text.Json.Serialization") continue;
                if (attribute is JsonIgnoreAttribute skip) ignore = skip.Condition;
                else if (attribute is JsonPropertyNameAttribute rename) name = rename.Name;
                else return null; // [JsonInclude], [JsonConverter]...: reflection knows them all
            }

            if (ignore == JsonIgnoreCondition.Always)
                ignored[member.Name] = member.IsVirtualProperty ? member.ValueType : null;
            entries.Add(new Entry(member, name, ignore, write));
        }

        return entries;
    }

    private static int Depth(Type type)
    {
        var depth = 0;
        for (var t = type.BaseType; t is not null; t = t.BaseType) depth++;
        return depth;
    }
}
