using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Lists;
using Laniakea.Persistence;

namespace Laniakea.Model;

/// <summary>A <c>List&lt;TItem&gt;</c>: JSON as an array, and the editable list control.</summary>
internal sealed class ListOps<TItem> : TypeOps<List<TItem>>
{
    public ListOps() => Add<TItem>();

    public override bool IsCollection => true;

    public override Control? ListControl(string? titleFrom, int max) => new ListControl<TItem>(titleFrom, max);

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateListInfo<List<TItem>, TItem>(options, new JsonCollectionInfoValues<List<TItem>> { ObjectCreator = static () => [] });
}

/// <summary>A <c>TItem[]</c>.</summary>
internal sealed class ArrayOps<TItem> : TypeOps<TItem[]>
{
    public ArrayOps() => Add<TItem>();

    public override bool IsCollection => true;

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateArrayInfo<TItem>(options, new JsonCollectionInfoValues<TItem[]>());
}

/// <summary>A queue saved in dequeue order and restored in that same order.</summary>
internal sealed class QueueOps<TItem> : TypeOps<Queue<TItem>>
{
    public QueueOps() => Add<TItem>();

    public override bool IsCollection => true;

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateQueueInfo<Queue<TItem>, TItem>(options,
            new JsonCollectionInfoValues<Queue<TItem>> { ObjectCreator = static () => new Queue<TItem>() });
}

/// <summary>A <c>HashSet&lt;TItem&gt;</c>.</summary>
internal sealed class SetOps<TItem> : TypeOps<HashSet<TItem>>
{
    public SetOps() => Add<TItem>();

    public override bool IsCollection => true;

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateISetInfo<HashSet<TItem>, TItem>(options, new JsonCollectionInfoValues<HashSet<TItem>> { ObjectCreator = static () => [] });
}

/// <summary>A collection interface (<c>IList&lt;T&gt;</c>, <c>IReadOnlyList&lt;T&gt;</c>, <c>IEnumerable&lt;T&gt;</c>...): read into a list, like System.Text.Json does.</summary>
internal sealed class InterfaceOps<TCollection, TItem> : TypeOps<TCollection>
{
    public InterfaceOps() => Add<TItem>();

    public override bool IsCollection => true;

    public override JsonTypeInfo? Json(JsonSerializerOptions options)
    {
        var type = typeof(TCollection);
        if (type == typeof(IList<TItem>)) return JsonMetadataServices.CreateIListInfo<IList<TItem>, TItem>(options, new());
        if (type == typeof(ICollection<TItem>)) return JsonMetadataServices.CreateICollectionInfo<ICollection<TItem>, TItem>(options, new());
        if (type == typeof(ISet<TItem>)) return JsonMetadataServices.CreateISetInfo<ISet<TItem>, TItem>(options, new());
        if (type == typeof(IReadOnlyList<TItem>)) return JsonMetadataServices.CreateIEnumerableInfo<IReadOnlyList<TItem>, TItem>(options, new());
        if (type == typeof(IReadOnlyCollection<TItem>)) return JsonMetadataServices.CreateIEnumerableInfo<IReadOnlyCollection<TItem>, TItem>(options, new());
        if (type == typeof(IEnumerable<TItem>)) return JsonMetadataServices.CreateIEnumerableInfo<IEnumerable<TItem>, TItem>(options, new());
        return null;
    }

    /// <summary>The interfaces this handles.</summary>
    public static bool Fits(Type type) =>
        type == typeof(IList<TItem>) || type == typeof(ICollection<TItem>) || type == typeof(ISet<TItem>)
        || type == typeof(IReadOnlyList<TItem>) || type == typeof(IReadOnlyCollection<TItem>) || type == typeof(IEnumerable<TItem>);
}

/// <summary>A <c>Dictionary&lt;TKey, TValue&gt;</c>, and its two interfaces.</summary>
internal sealed class DictionaryOps<TKey, TValue> : TypeOps<Dictionary<TKey, TValue>> where TKey : notnull
{
    public DictionaryOps()
    {
        Add<TKey>();
        Add<TValue>();
    }

    public override bool IsCollection => true;

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateDictionaryInfo<Dictionary<TKey, TValue>, TKey, TValue>(options,
            new JsonCollectionInfoValues<Dictionary<TKey, TValue>> { ObjectCreator = static () => [] });

    /// <summary>Registers the dictionary and its interfaces.</summary>
    public static void Register()
    {
        Add(new DictionaryOps<TKey, TValue>());
        Add(new Interface<IDictionary<TKey, TValue>>());
        Add(new Interface<IReadOnlyDictionary<TKey, TValue>>());
    }

    private sealed class Interface<TCollection> : TypeOps<TCollection>
    {
        public override bool IsCollection => true;

        public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
            typeof(TCollection) == typeof(IDictionary<TKey, TValue>)
                ? JsonMetadataServices.CreateIDictionaryInfo<IDictionary<TKey, TValue>, TKey, TValue>(options, new())
                : JsonMetadataServices.CreateIReadOnlyDictionaryInfo<IReadOnlyDictionary<TKey, TValue>, TKey, TValue>(options, new());
    }
}

/// <summary>A <c>T?</c> for any struct <c>T</c>: null, or the value written as <c>T</c> is.</summary>
internal sealed class NullableOps<TNullable, T> : TypeOps<TNullable>
{
    public NullableOps() => Add<T>();

    public override JsonTypeInfo? Json(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateValueInfo<TNullable>(options, new NullableConverter(ValueJson.Info<T>(options)));

    // Boxing moves between T and T? (a boxed T unboxes as T?), so no struct constraint is needed.
    private sealed class NullableConverter(JsonTypeInfo<T> inner) : JsonConverter<TNullable>
    {
        public override bool HandleNull => true;

        public override TNullable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Null ? default! : (TNullable)(object)JsonSerializer.Deserialize(ref reader, inner)!;

        public override void Write(Utf8JsonWriter writer, TNullable value, JsonSerializerOptions options)
        {
            if (value is null) writer.WriteNullValue();
            else JsonSerializer.Serialize(writer, (T)(object)value, inner);
        }
    }
}
