using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Laniakea.Lists;

internal sealed partial class ListProjection
{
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
}
