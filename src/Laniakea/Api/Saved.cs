using System.Text.Json;
using System.Text.Json.Nodes;

namespace Laniakea;

/// <summary>
/// A value saved in the settings file without a field in your settings class,
/// for immediate widgets and code pages. Make one with
/// <see cref="LaniakeaApp{TSettings}.Saved{T}"/>; a widget that takes it saves
/// what the user picks, and setting <see cref="Value"/> from code saves too.
/// <code>var volume = menu.Saved("volume", 0.8f);
/// menu.Pages.Add("Sound", ui => ui.Slider("Volume", volume, 0f, 1f));</code>
/// </summary>
/// <typeparam name="T">Anything System.Text.Json can write: numbers, bools, strings, enums, lists, records.</typeparam>
public sealed class Saved<T> : Persistence.ISavedValue
{
    // Set from any thread (a panel's place, an app's volume) while the menu reads it every frame.
    private readonly object _gate = new();
    private T _value;

    internal Saved(string key, T defaultValue)
    {
        Model.TypeOps.Add<T>(); // its JSON from code, not reflection (Native AOT)
        Key = key;
        Default = defaultValue;
        _value = defaultValue;
    }

    /// <summary>The name it is saved under, in the settings file's <c>values</c> section.</summary>
    public string Key { get; }

    /// <summary>The value it starts with when nothing was saved.</summary>
    public T Default { get; }

    /// <summary>The value. Setting it marks the settings file to be saved.</summary>
    public T Value
    {
        get
        {
            lock (_gate) return _value;
        }
        set
        {
            lock (_gate)
            {
                if (EqualityComparer<T>.Default.Equals(_value, value)) return;
                _value = value;
                Changed = true;
            }
        }
    }

    /// <summary>Shorthand for <see cref="Value"/>.</summary>
    public static implicit operator T(Saved<T> saved) => saved.Value;

    /// <summary>A read-modify-write that no other thread can interleave (a record with several fields).</summary>
    internal void Update(Func<T, T> change)
    {
        lock (_gate)
        {
            var next = change(_value);
            if (EqualityComparer<T>.Default.Equals(_value, next)) return;
            _value = next;
            Changed = true;
        }
    }

    /// <summary>The same, with an argument a static callback can use: no closure is made per call.</summary>
    internal void Update<TArg>(TArg argument, Func<T, TArg, T> change)
    {
        lock (_gate)
        {
            var next = change(_value, argument);
            if (EqualityComparer<T>.Default.Equals(_value, next)) return;
            _value = next;
            Changed = true;
        }
    }

    internal bool Changed { get; set; }

    bool Persistence.ISavedValue.TakeChanged()
    {
        lock (_gate)
        {
            var changed = Changed;
            Changed = false;
            return changed;
        }
    }

    JsonNode? Persistence.ISavedValue.Write()
    {
        lock (_gate) return Persistence.ValueJson.Write(_value);
    }

    void Persistence.ISavedValue.Read(JsonNode? json)
    {
        try
        {
            if (json is null)
            {
                // A missing key never calls Read; an explicit null does.
                if (default(T) is null)
                    lock (_gate) _value = default!;
            }
            else if (Persistence.ValueJson.Read<T>(json) is { } read)
            {
                lock (_gate) _value = read;
            }
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException or FormatException)
        {
            // An unreadable value keeps its default.
        }
    }
}
