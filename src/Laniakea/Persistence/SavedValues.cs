using System.Text.Json.Nodes;

namespace Laniakea.Persistence;

/// <summary>One saved value, as the settings file sees it.</summary>
internal interface ISavedValue
{
    /// <summary>True once after the value changed.</summary>
    bool TakeChanged();

    /// <summary>The value as JSON.</summary>
    JsonNode? Write();

    /// <summary>Puts a saved value back; one that doesn't fit is ignored.</summary>
    void Read(JsonNode? json);
}

/// <summary>
/// The settings file's <c>values</c> section: every <see cref="Saved{T}"/> by
/// key. Values read before their <c>Saved</c> exists wait here until it is made.
/// </summary>
internal sealed class SavedValues
{
    private readonly object _gate = new();
    private readonly Dictionary<string, ISavedValue> _values = [];
    private readonly List<ISavedValue> _list = [];
    private JsonObject _loaded = [];

    public int Count
    {
        get
        {
            lock (_gate) return _values.Count;
        }
    }

    /// <summary>The <see cref="Saved{T}"/> for <paramref name="key"/>, made the first time (with what the file holds, if anything).</summary>
    public Saved<T> Get<T>(string key, T defaultValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_gate)
        {
            if (_values.TryGetValue(key, out var existing))
                return existing as Saved<T> ?? throw new InvalidOperationException(
                    $"\"{key}\" is already a saved value of another type. Use one key per value.");
            var saved = new Saved<T>(key, defaultValue);
            if (_loaded.TryGetPropertyValue(key, out var json)) ((ISavedValue)saved).Read(json);
            _values[key] = saved;
            _list.Add(saved);
            return saved;
        }
    }

    public void Read(JsonObject values)
    {
        lock (_gate)
        {
            _loaded = values;
            foreach (var (key, value) in _values)
                if (values.TryGetPropertyValue(key, out var json)) value.Read(json);
        }
    }

    public JsonObject Write()
    {
        lock (_gate)
        {
            var json = new JsonObject();
            foreach (var (key, json2) in _loaded) json[key] = json2?.DeepClone(); // values whose Saved isn't made yet stay in the file
            foreach (var (key, value) in _values) json[key] = value.Write();
            return json;
        }
    }

    /// <summary>True if any value changed since the last call. Once a frame; no allocation.</summary>
    public bool TakeChanged()
    {
        var changed = false;
        lock (_gate)
        {
            for (var i = 0; i < _list.Count; i++)
                changed |= _list[i].TakeChanged();
        }

        return changed;
    }
}
