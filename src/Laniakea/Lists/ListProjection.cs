using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Lists;

[Flags]
internal enum ListTransfer { Disk = 1, Code = 2, CodeWithoutKeys = 4, Bridge = 8 }

/// <summary>Privacy filters for external ListOf payloads, using the existing JSON names and format.</summary>
internal sealed class ListProjection
{
    internal const string LocalOnly = "Lists with local-only or untyped fields cannot be replaced here. Edit the list items in the menu.";

    private const ListTransfer All = ListTransfer.Disk | ListTransfer.Code | ListTransfer.CodeWithoutKeys | ListTransfer.Bridge;
    private const ListTransfer Shared = All & ~ListTransfer.Disk;

    private sealed class Shape
    {
        public readonly Dictionary<string, ListTransfer> Fields = new(StringComparer.Ordinal);
        public readonly HashSet<Type> Children = [];
        public ListTransfer Protected;
    }

    private readonly Dictionary<Type, Shape> _shapes = [];
    private readonly ListTransfer _protected;
    private readonly bool _unavailable;
    private readonly JsonSerializerOptions _disk, _code, _withoutKeys, _bridge;

    public ListProjection(Type type)
    {
        try
        {
            Inspect(type);
            // The schema may contain ordinary cyclic JSON types. Carry
            // restrictions up the graph until every parent knows about them.
            bool changed;
            do
            {
                changed = false;
                foreach (var shape in _shapes.Values)
                    foreach (var child in shape.Children)
                    {
                        var combined = shape.Protected | _shapes[child].Protected;
                        changed |= combined != shape.Protected;
                        shape.Protected = combined;
                    }
            }
            while (changed);
            _protected = _shapes[type].Protected;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException)
        {
            _unavailable = true;
            _protected = All;
        }

        _disk = Options(ListTransfer.Disk, ValueJson.Options);
        _code = Options(ListTransfer.Code, ValueJson.Options);
        _withoutKeys = Options(ListTransfer.CodeWithoutKeys, ValueJson.Options);
        _bridge = Options(ListTransfer.Bridge, ValueJson.Bridge);
    }

    public bool Protects(ListTransfer transfer) => (_protected & transfer) != 0;

    public JsonSerializerOptions For(ListTransfer transfer)
    {
        if (_unavailable) throw Unavailable();
        return transfer switch
        {
            ListTransfer.Bridge => _bridge,
            ListTransfer.Code => _code,
            ListTransfer.CodeWithoutKeys => _withoutKeys,
            _ => _disk,
        };
    }

    private JsonSerializerOptions Options(ListTransfer transfer, JsonSerializerOptions fallback)
    {
        if (!Protects(transfer)) return fallback;
        var options = new JsonSerializerOptions(fallback)
        {
            // Protected Bridge lists are output-only. Resolve exact names
            // before removing exclusions that differ only by letter case.
            PropertyNameCaseInsensitive = false,
            TypeInfoResolver = JsonTypeInfoResolver.Combine(new PrimitiveObject(),
                fallback.TypeInfoResolver!.WithAddedModifier(info => Filter(info, transfer))),
        };
        options.MakeReadOnly();
        return options;
    }

    private void Inspect(Type type)
    {
        if (_shapes.ContainsKey(type)) return;
        if (_shapes.Count >= 128) throw new NotSupportedException("The list's JSON schema is too large to check.");
        var shape = _shapes[type] = new Shape();
        if (type == typeof(object))
        {
            // Runtime DTOs behind an object cannot have their exclusions
            // established statically. Plain boxed JSON scalars remain safe.
            shape.Protected = All;
            return;
        }

        var info = ValueJson.Options.GetTypeInfo(type);
        var objectShape = info.Kind is JsonTypeInfoKind.Object or JsonTypeInfoKind.None;
        if (objectShape && (Shapes.IsGenerated(type) || Fallback.Allowed && type.Assembly != typeof(object).Assembly))
            foreach (var member in Shapes.Of(type))
            {
                if (member.IsStatic || member.Kind == MemberKind.Method) continue;
                var mask = member.Has<NotSavedAttribute>() ? All : member.Has<NotSharedAttribute>() ? Shared : 0;
                if (member.Has<KeybindAttribute>() || member.ValueType == typeof(Key)) mask |= ListTransfer.CodeWithoutKeys;
                if (mask != 0)
                {
                    var name = member.Attribute<JsonPropertyNameAttribute>()?.Name ?? member.Name;
                    shape.Fields[name] = shape.Fields.GetValueOrDefault(name) | mask;
                    shape.Protected |= mask;
                }
                // An opaque serializer can bypass the usual JSON properties,
                // including a conventional public DTO member's restrictions.
                if (info.Kind == JsonTypeInfoKind.None &&
                    (member.PublicGet || member.PublicSet || member.Has<ListOfAttribute>() || Nested.Holds(member)))
                    shape.Children.Add(member.ValueType);
            }

        if (info.ElementType is { } element) shape.Children.Add(element);
        if (info.KeyType is { } key) shape.Children.Add(key);
        if (info.PolymorphismOptions is { } polymorphic)
            foreach (var derived in polymorphic.DerivedTypes) shape.Children.Add(derived.DerivedType);
        foreach (var property in info.Properties)
            if (property.Get is not null || property.Set is not null)
                shape.Children.Add(property.PropertyType);
        foreach (var child in shape.Children) Inspect(child);
    }

    private void Filter(JsonTypeInfo info, ListTransfer transfer)
    {
        if (!_shapes.TryGetValue(info.Type, out var shape) || (shape.Protected & transfer) == 0) return;
        if (info.KeyType is { } key && _shapes.TryGetValue(key, out var keyShape) && (keyShape.Protected & transfer) != 0)
            throw Unavailable(); // a JSON object key cannot be projected as an object
        if (info.Kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary) return;
        // An opaque converter, extension-data bag, or polymorphic contract
        // does not expose a closed set of JSON members we can safely remove.
        if (info.Kind != JsonTypeInfoKind.Object || info.PolymorphismOptions is not null ||
            info.Properties.Any(property => property.IsExtensionData)) throw Unavailable();

        for (var i = info.Properties.Count - 1; i >= 0; i--)
        {
            var property = info.Properties[i];
            if ((shape.Fields.GetValueOrDefault(property.Name) & transfer) != 0)
            {
                info.Properties.RemoveAt(i);
                // Old files can still contain the excluded property. Never
                // send its old value through a converter or into a setter.
                info.UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip;
            }
            else if (property.CustomConverter is not null &&
                     _shapes.TryGetValue(property.PropertyType, out var child) && (child.Protected & transfer) != 0)
                throw Unavailable();
        }
    }

    // Match System.Text.Json's boxed scalar round-trip without letting an
    // undeclared runtime DTO (or its converter) bypass a list's projection.
    private sealed class PrimitiveObject : JsonConverter<object>, IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) =>
            type == typeof(object) ? JsonMetadataServices.CreateValueInfo<object>(options, this) : null;

        public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var element = document.RootElement;
            return Scalar(element) ? element.Clone() : throw Unavailable();
        }

        public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
        {
            if (value is JsonElement element && Scalar(element)) element.WriteTo(writer);
            else if (value is string or char or bool or byte or sbyte or short or ushort or int or uint or
                       long or ulong or float or double or decimal or Enum or DateTime or Guid)
                JsonSerializer.Serialize(writer, value, options.GetTypeInfo(value.GetType()));
            else throw Unavailable();
        }

        private static bool Scalar(JsonElement value) =>
            value.ValueKind is JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Number or JsonValueKind.String;
    }

    internal static IOException Unavailable() =>
        new("Couldn't safely serialize this list. Use declared item fields with a standard JSON shape.");
}
