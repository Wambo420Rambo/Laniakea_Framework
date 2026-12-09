using System.Runtime.CompilerServices;

namespace Laniakea.Configs;

/// <summary>
/// What the Configs card edits: the store, the config loaded or saved last,
/// each config's hotkey and the config loaded at start (all remembered between runs).
/// </summary>
internal sealed class ConfigList(ConfigStore store)
{
    public ConfigStore Store { get; } = store;
    public string Active { get; set; } = "";

    /// <summary>Config name to the key that loads it, at any time (menu open or not).</summary>
    public Dictionary<string, Key> Hotkeys { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The config loaded when the app starts, or empty.</summary>
    public string Autoload { get; set; } = "";

    // Each config key's state last frame, so a held key loads once.
    internal Dictionary<string, bool> KeysDown { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Marks the member the Configs card is drawn for (Laniakea UI's own Configs page).</summary>
internal sealed class ConfigsAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(ConfigList));
        return new ConfigsControl();
    }
}
