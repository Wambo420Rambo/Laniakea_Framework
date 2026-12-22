using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>
/// How setting values are written as JSON: System.Text.Json with public fields
/// included and enums by name. The metadata comes from code made at compile
/// time (the types generated shapes use, and the built-in value types), so
/// saving needs no reflection; any other type falls back to System.Text.Json's
/// reflection, as before. The written JSON is the same either way.
/// </summary>
internal static class ValueJson
{
    /// <summary>Settings files, configs, <c>Saved&lt;T&gt;</c>.</summary>
    public static readonly JsonSerializerOptions Options = Make(bridge: false);

    /// <summary>Lists on the bridge: readable text (no \u escapes), any letter case, NaN allowed.</summary>
    public static readonly JsonSerializerOptions Bridge = Make(bridge: true);

    public static JsonNode? Write<T>(T value) => JsonSerializer.SerializeToNode(value, Info<T>(Options));

    public static T? Read<T>(JsonNode json) => json.Deserialize(Info<T>(Options));

    public static object? Read(string json, Type type) => JsonSerializer.Deserialize(json, Options.GetTypeInfo(type));

    /// <summary>The options' metadata for <typeparamref name="T"/> (made once per options).</summary>
    public static JsonTypeInfo<T> Info<T>(JsonSerializerOptions options) => (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));

    /// <summary>Metadata without reflection for <typeparamref name="T"/>, or null to leave it to reflection.</summary>
    public static JsonTypeInfo? Metadata<T>(JsonSerializerOptions options)
    {
        if (Scalar<T>(options) is { } converter) return JsonMetadataServices.CreateValueInfo<T>(options, converter);
        if (typeof(T).IsEnum) return JsonMetadataServices.CreateValueInfo<T>(options, new EnumNameConverter<T>());
        return ShapeJson.Object<T>(options);
    }

    private static JsonConverter<T>? Scalar<T>(JsonSerializerOptions options)
    {
        object? converter = Type.GetTypeCode(typeof(T)) switch
        {
            TypeCode.Boolean => JsonMetadataServices.BooleanConverter,
            TypeCode.Byte => JsonMetadataServices.ByteConverter,
            TypeCode.SByte => JsonMetadataServices.SByteConverter,
            TypeCode.Int16 => JsonMetadataServices.Int16Converter,
            TypeCode.UInt16 => JsonMetadataServices.UInt16Converter,
            TypeCode.Int32 => JsonMetadataServices.Int32Converter,
            TypeCode.UInt32 => JsonMetadataServices.UInt32Converter,
            TypeCode.Int64 => JsonMetadataServices.Int64Converter,
            TypeCode.UInt64 => JsonMetadataServices.UInt64Converter,
            TypeCode.Single => JsonMetadataServices.SingleConverter,
            TypeCode.Double => JsonMetadataServices.DoubleConverter,
            TypeCode.Decimal => JsonMetadataServices.DecimalConverter,
            TypeCode.Char => JsonMetadataServices.CharConverter,
            TypeCode.String => JsonMetadataServices.StringConverter,
            TypeCode.DateTime => JsonMetadataServices.DateTimeConverter,
            _ => null,
        };
        if (typeof(T).IsEnum) return null; // GetTypeCode gives the underlying type's code
        converter ??= typeof(T) switch
        {
            var t when t == typeof(TimeSpan) => JsonMetadataServices.TimeSpanConverter,
            var t when t == typeof(TimeOnly) => JsonMetadataServices.TimeOnlyConverter,
            var t when t == typeof(DateOnly) => JsonMetadataServices.DateOnlyConverter,
            var t when t == typeof(DateTimeOffset) => JsonMetadataServices.DateTimeOffsetConverter,
            var t when t == typeof(Guid) => JsonMetadataServices.GuidConverter,
            var t when t == typeof(Vector2) => new VectorConverter<Vector2>(),
            var t when t == typeof(Vector3) => new VectorConverter<Vector3>(),
            var t when t == typeof(Vector4) => new VectorConverter<Vector4>(),
            var t when t == typeof(Quaternion) => new VectorConverter<Quaternion>(),
            var t when t == typeof(Panels.PanelState) => new PanelStateConverter(), // Laniakea's own saved struct: no generated shape
            var t when t == typeof(int?) => JsonMetadataServices.GetNullableConverter(JsonMetadataServices.CreateValueInfo<int>(options, JsonMetadataServices.Int32Converter)),
            var t when t == typeof(float?) => JsonMetadataServices.GetNullableConverter(JsonMetadataServices.CreateValueInfo<float>(options, JsonMetadataServices.SingleConverter)),
            var t when t == typeof(double?) => JsonMetadataServices.GetNullableConverter(JsonMetadataServices.CreateValueInfo<double>(options, JsonMetadataServices.DoubleConverter)),
            var t when t == typeof(bool?) => JsonMetadataServices.GetNullableConverter(JsonMetadataServices.CreateValueInfo<bool>(options, JsonMetadataServices.BooleanConverter)),
            _ => null,
        };
        return converter as JsonConverter<T>;
    }

    /// <param name="bridge">The bridge's options (see <see cref="Bridge"/>).</param>
    /// <param name="reflection">
    /// False: only generated metadata; any other type throws a NotSupportedException that
    /// names it. That is what a trimmed or Native AOT app gets (<see cref="Fallback"/>); tests ask for it directly.
    /// </param>
    internal static JsonSerializerOptions Make(bool bridge, bool reflection = true)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        if (reflection && Fallback.Allowed)
        {
            options.TypeInfoResolver = JsonTypeInfoResolver.Combine(new Generated(), Reflection());
            options.Converters.Add(new EnumNames()); // for enums in types left to reflection
        }
        else
        {
            options.TypeInfoResolver = JsonTypeInfoResolver.Combine(new Generated(), new Uncovered());
        }

        if (bridge)
        {
            options.TypeInfoResolver = BridgeBytes.Before(options.TypeInfoResolver!).WithAddedModifier(BridgeAliases.Add);
            options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            options.PropertyNameCaseInsensitive = true;
            options.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
        }

        return options;
    }

    [RequiresUnreferencedCode(Fallback.Reason)]
    [RequiresDynamicCode(Fallback.Reason)]
    private static IJsonTypeInfoResolver Reflection() => new DefaultJsonTypeInfoResolver();

    // Metadata from TypeOps, plus the framework-owned types they don't register: a
    // module initializer (or the type's first use) is not guaranteed before a panel
    // is written, so PanelState must resolve even without a TypeOps entry.
    private sealed class Generated : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) =>
            TypeOps.Registered(type)?.Json(options)
            ?? (type == typeof(Panels.PanelState)
                ? JsonMetadataServices.CreateValueInfo<Panels.PanelState>(options, new PanelStateConverter())
                : null);
    }

    // Without reflection: a type nothing generated metadata for is an error that names it.
    private sealed class Uncovered : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) => throw Fallback.Missing(
            $"Laniakea can't save a {TypeNames.Friendly(type)} without reflection",
            "Saved values can be numbers, bool, string, enums, date and time types, vectors, nullables of those, classes and records " +
            "(no System.Text.Json attributes other than [JsonIgnore] and [JsonPropertyName]), and lists, arrays, queues, sets and dictionaries of those, " +
            "used by a member of a settings class or by menu.Saved. Or give the control its own ToJson and FromJson.");
    }
}
