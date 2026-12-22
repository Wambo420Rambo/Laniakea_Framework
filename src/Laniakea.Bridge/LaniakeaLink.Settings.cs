using System;

namespace Laniakea.Bridge;

// The menu's settings as received, each with the last value parsed from it.
public sealed partial class LaniakeaLink
{
    private sealed class SettingEntry(string text)
    {
        public string Text = text;
        // Raised on every change, so a reader can tell its parsed copy is stale.
        public int Version;
        // The last Get<T>: which T, its value (boxed once per change) and whether it converted.
        public Type? CachedType;
        public object? Cached;
        public bool CachedOk;
    }

    // Raised each time the settings are cleared, so handles drop entries of a menu that left.
    private int _generation;
    private bool _saidSettingLimit;
    private volatile bool _incomplete;

    /// <summary>At least one setting was skipped in this session. Cached values may be stale until reconnect.</summary>
    internal bool SyncIncomplete => Connected && _incomplete;
    private const int SettingByteLimit = 8 * 1024 * 1024;
    private long _settingBytes;

    // Called under _gate. True if the peer's setting was accepted.
    private bool Store(string name, string text)
    {
        if (!LineFramer.ValidName(name)) return false;
        if (!_values.TryGetValue(name, out var entry))
        {
            var bytes = LineFramer.RetainedBytes(name) + LineFramer.RetainedBytes(text);
            if (_values.Count >= MaxTracked || _settingBytes + bytes > SettingByteLimit)
                return ReportSettingLimit(_values.Count >= MaxTracked);
            _values[name] = new SettingEntry(text);
            _settingBytes += bytes;
        }
        else if (entry.Text != text)
        {
            var bytes = LineFramer.RetainedBytes(text) - LineFramer.RetainedBytes(entry.Text);
            if (_settingBytes + bytes > SettingByteLimit) return ReportSettingLimit();
            _settingBytes += bytes;
            entry.Text = text;
            entry.Version++;
            entry.CachedType = null;
            entry.Cached = null;
        }
        return true;
    }

    private bool ReportSettingLimit(bool names = false)
    {
        if (!_saidSettingLimit)
        {
            _saidSettingLimit = true;
            _incomplete = true;
            Say(names
                ? $"The menu sent over {MaxTracked} different settings; new setting names are ignored."
                : "The shared settings memory budget was reached; extra data is ignored.");
        }
        return false;
    }

    private static class Cacheable<T>
    {
        public static readonly bool Value = Values.CanCache(typeof(T));
    }

    /// <summary>
    /// A setting, converted to <typeparamref name="T"/> (bool, numbers, enums,
    /// strings), or <paramref name="fallback"/> when the menu isn't connected,
    /// has no such setting, or it doesn't convert. Nested settings are "Card.Name".
    /// </summary>
    /// <remarks>
    /// A scalar, vector or string is parsed once per change and kept, so reading it every
    /// frame allocates nothing; a list is parsed on every call, because the caller may
    /// change the list it gets. <see cref="Setting{T}"/> also skips the name lookup.
    /// </remarks>
    public T Get<T>(string name, T fallback = default!)
    {
        string text;
        int version;
        SettingEntry entry;
        lock (_gate)
        {
            if (_readySession is null) return fallback;
            if (!_values.TryGetValue(name, out var found))
            {
                ReportMissing(name, "Get");
                return fallback;
            }

            entry = found;
            if (entry.CachedType == typeof(T)) return entry.CachedOk ? (T)entry.Cached! : fallback;
            (text, version) = (entry.Text, entry.Version);
        }

        var ok = Values.TryParse(text, out T value);
        if (Cacheable<T>.Value)
        {
            lock (_gate)
            {
                // Same entry, not just the same version: a reconnect starts again at 0.
                if (_values.TryGetValue(name, out var current) && ReferenceEquals(current, entry) && entry.Version == version)
                    (entry.CachedType, entry.Cached, entry.CachedOk) = (typeof(T), ok ? value : null, ok);
            }
        }

        if (ok) return value;
        CannotConvert("Get", name, typeof(T).Name, text, Values.TakeLastFailure());
        return fallback;
    }

    /// <summary>
    /// A handle to one setting, for code that reads it every frame:
    /// <code>var fov = link.Setting("Aim.Fov", 90f);
    /// // every frame:
    /// camera.fieldOfView = fov.Value;</code>
    /// <see cref="LinkSetting{T}.Value"/> follows the menu like <see cref="Get{T}"/> (the
    /// fallback while disconnected, missing or not convertible), but finds the setting once
    /// per connection. Scalars, vectors and strings parse once per change; collections are fresh
    /// copies on each read. Create handles once, not per frame.
    /// </summary>
    public LinkSetting<T> Setting<T>(string name, T fallback = default!)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        return new LinkSetting<T>(this, name, fallback);
    }

    internal T Read<T>(LinkSetting<T> handle)
    {
        string text;
        int version;
        SettingEntry entry;
        lock (_gate)
        {
            if (_readySession is null) return handle.Fallback;
            if (handle.Entry is null || handle.Generation != _generation)
            {
                if (!_values.TryGetValue(handle.Name, out var found))
                {
                    ReportMissing(handle.Name, "Setting");
                    return handle.Fallback;
                }

                (handle.Entry, handle.Generation, handle.Version) = (found, _generation, -1);
            }

            entry = (SettingEntry)handle.Entry;
            if (Cacheable<T>.Value && entry.Version == handle.Version)
                return handle.Ok ? handle.Parsed : handle.Fallback;
            (text, version) = (entry.Text, entry.Version);
        }

        var ok = Values.TryParse(text, out T value);
        if (Cacheable<T>.Value)
        {
            lock (_gate)
            {
                if (handle.Generation == _generation && ReferenceEquals(handle.Entry, entry) && entry.Version == version)
                    (handle.Version, handle.Parsed, handle.Ok) = (version, value, ok);
            }
        }

        if (ok) return value;
        CannotConvert("Setting", handle.Name, typeof(T).Name, text, Values.TakeLastFailure());
        return handle.Fallback;
    }
}
