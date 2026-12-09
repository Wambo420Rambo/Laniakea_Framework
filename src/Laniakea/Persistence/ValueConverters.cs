using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Laniakea.Persistence;

/// <summary>
/// An enum by name, like <see cref="JsonStringEnumConverter"/>: <c>"Fast"</c>,
/// flags as <c>"Fast, Quiet"</c>, a value without a name as its number. Reads
/// names in any letter case, and numbers.
/// </summary>
internal sealed class EnumNameConverter<T> : JsonConverter<T>
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (!string.IsNullOrWhiteSpace(text) && !char.IsAsciiDigit(text.TrimStart()[0]) && Enum.TryParse(typeof(T), text, ignoreCase: true, out var named))
                return (T)named!;
            throw new JsonException($"\"{text}\" is not a {typeof(T).Name}.");
        }

        if (reader.TokenType == JsonTokenType.Number)
            return (T)(reader.TryGetInt64(out var number) ? Enum.ToObject(typeof(T), number) : Enum.ToObject(typeof(T), reader.GetUInt64()));
        throw new JsonException($"A {typeof(T).Name} is written as its name.");
    }

    // Enum keys of a dictionary: the name, as System.Text.Json writes them.
    public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return Enum.TryParse(typeof(T), text, ignoreCase: true, out var value) ? (T)value! : throw new JsonException($"\"{text}\" is not a {typeof(T).Name}.");
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value!.ToString()!);

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        var text = value!.ToString()!;
        if (text.Length > 0 && (char.IsAsciiDigit(text[0]) || text[0] == '-')) writer.WriteRawValue(text);
        else writer.WriteStringValue(text);
    }
}

/// <summary>The <see cref="EnumNameConverter{T}"/> for enums inside types left to System.Text.Json's reflection.</summary>
internal sealed class EnumNames : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    // Only in options with the reflection fallback on, so TypeOps may make it by reflection too.
    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        Model.TypeOps.For(typeToConvert).EnumConverter();
}

/// <summary><c>Vector2/3/4</c> and <c>Quaternion</c> as <c>{"X":1,"Y":2,...}</c>, like their public fields.</summary>
internal sealed class VectorConverter<T> : JsonConverter<T> where T : struct
{
    private static readonly string[] Axes = ["X", "Y", "Z", "W"];
    private static readonly int Size = Unsafe.SizeOf<T>() / sizeof(float);

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException($"A {typeof(T).Name} is written as {{\"X\":..}}.");
        Span<float> axes = stackalloc float[4];
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            var index = Array.FindIndex(Axes, 0, Size, axis => string.Equals(axis, name,
                options.PropertyNameCaseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
            if (index >= 0) axes[index] = reader.GetSingle();
            else reader.Skip();
        }

        if (reader.TokenType != JsonTokenType.EndObject) throw new JsonException();
        return Unsafe.As<float, T>(ref axes[0]);
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        ref var axes = ref Unsafe.As<T, float>(ref value);
        writer.WriteStartObject();
        for (var i = 0; i < Size; i++) writer.WriteNumber(Axes[i], Unsafe.Add(ref axes, i));
        writer.WriteEndObject();
    }
}