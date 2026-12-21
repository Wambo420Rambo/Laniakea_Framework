using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Laniakea.Persistence;

/// <summary>
/// The bridge writes a <c>byte[]</c> as a JSON array of numbers, as the game side
/// (Laniakea.Bridge) writes and reads it, not as System.Text.Json's Base64 text.
/// Base64 is still read, from a game that sends it that way.
/// </summary>
internal sealed class BridgeBytes : JsonConverter<byte[]>
{
    /// <summary>Puts the converter in front of <paramref name="resolver"/>, for byte[] only.</summary>
    public static IJsonTypeInfoResolver Before(IJsonTypeInfoResolver resolver) =>
        JsonTypeInfoResolver.Combine(new Resolver(), resolver);

    public override byte[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return reader.GetBytesFromBase64();
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A byte[] is an array of numbers from 0 to 255.");
        var bytes = new List<byte>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetByte(out var value))
                throw new JsonException("A byte[] is an array of numbers from 0 to 255.");
            bytes.Add(value);
        }

        return [.. bytes];
    }

    public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value) writer.WriteNumberValue(item);
        writer.WriteEndArray();
    }

    private sealed class Resolver : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) =>
            type == typeof(byte[]) ? JsonMetadataServices.CreateValueInfo<byte[]>(options, new BridgeBytes()) : null;
    }
}