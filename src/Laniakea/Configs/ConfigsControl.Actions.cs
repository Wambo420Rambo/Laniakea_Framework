using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Configs;

// Saving and loading configs, their hotkeys and load-at-start, and how the card is saved.
internal sealed partial class ConfigsControl
{
    private readonly Dictionary<string, KeybindControl> _keyChips = new(StringComparer.OrdinalIgnoreCase);

    public override JsonNode? ToJson(ConfigList value)
    {
        var keys = new JsonObject();
        foreach (var (name, key) in value.Hotkeys)
            if (key != Key.None) keys[name] = key.ToString();
        return new JsonObject { ["active"] = value.Active, ["autoload"] = value.Autoload, ["keys"] = keys };
    }

    public override bool FromJson(JsonNode json, ref ConfigList value)
    {
        if (json.GetValueKind() == JsonValueKind.String) // before config hotkeys: just the active name
        {
            value.Active = json.GetValue<string>();
            return true;
        }

        if (json is not JsonObject saved) return false;
        value.Active = Text(saved["active"]);
        value.Autoload = Text(saved["autoload"]);
        value.Hotkeys.Clear();
        if (saved["keys"] is JsonObject keys)
            foreach (var (name, key) in keys)
                if (ConfigStore.IsExistingName(name) && Enum.TryParse<Key>(Text(key), out var parsed) &&
                    Enum.IsDefined(parsed) && parsed != Key.None)
                    value.Hotkeys[name] = parsed;
        return true;
    }

    private static string Text(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : "";

    // Power icon: loaded when the app starts. Only one config can be.
    private static void DrawStart(ControlContext context, ConfigList list, string name, Rect area, string part)
    {
        var theme = context.Theme;
        var on = string.Equals(list.Autoload, name, StringComparison.OrdinalIgnoreCase);
        var clicked = context.Clicked(area, out var hovered, part);
        if (hovered) Tooltip.Show(on ? "Loads when the app starts (click to stop)" : "Load this config when the app starts");
        context.Painter.Fill(area, on ? theme.AccentTint : hovered ? theme.Hover : default, theme.FrameRadius);
        context.Painter.Icon(Icon.Power, area.Inset(4f), on ? theme.Accent2 : hovered ? theme.Ink : theme.Ink3);
        if (!clicked) return;
        list.Autoload = on ? "" : name;
        context.Changed();
    }

    // The config's hotkey: click, then press a key (right-click or Backspace clears it).
    private void DrawKey(ControlContext context, ConfigList list, string name, Rect area, string id)
    {
        if (!_keyChips.TryGetValue(name, out var chip))
        {
            if (_keyChips.Count > 256) _keyChips.Clear();
            _keyChips[name] = chip = new KeybindControl();
        }

        var key = list.Hotkeys.GetValueOrDefault(name);
        var before = key;
        chip.Draw(context.Child(area, id), ref key);
        if (key == before) return;
        if (key == Key.None) list.Hotkeys.Remove(name);
        else list.Hotkeys[name] = key;
        context.Changed();
    }

    private static void Forget(ConfigList list, string name)
    {
        list.Hotkeys.Remove(name);
        if (string.Equals(list.Autoload, name, StringComparison.OrdinalIgnoreCase)) list.Autoload = "";
    }

    internal static string? Delete(ConfigList list, string name, string? expected = null)
    {
        if (list.Store.Delete(name, expected) is { } problem) return problem;
        if (string.Equals(list.Active, name, StringComparison.OrdinalIgnoreCase)) list.Active = "";
        Forget(list, name);
        list.KeysDown.Remove(name);
        return null;
    }

    private string? _overwrite, _revision;
    private long _overwriteUntil;

    internal bool ConfirmOverwrite(string name, long now, string? revision = null)
    {
        if (_overwrite == name && _revision == revision && now <= _overwriteUntil)
        {
            _overwrite = null;
            return true;
        }

        _overwrite = name;
        _revision = revision;
        _overwriteUntil = now + ArmMilliseconds;
        return false;
    }

    private void Save(ControlContext context, ConfigList list, string name, bool clear)
    {
        var selected = clear ? ConfigStore.Clean(name) : name;
        var existed = list.Store.Exists(selected);
        string? revision = null;
        if (existed)
        {
            try { revision = list.Store.Revision(selected); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _overwrite = null;
                Notifications.Show(error.Message, NoticeKind.Error);
                return;
            }
            var changed = _overwrite == selected && _revision != revision;
            if (!ConfirmOverwrite(selected, Environment.TickCount64, revision))
            {
                Notifications.Show(changed ? "Config changed. Review it before saving again."
                    : $"Save again to replace \"{selected}\".", NoticeKind.Info);
                return;
            }
        }
        else _overwrite = null;
        var problem = clear && !existed ? list.Store.Save(selected)
            : existed ? list.Store.SaveExisting(selected, revision) : "That config no longer exists.";
        if (!Report(problem, existed ? $"Saved over \"{selected}\"" : $"Saved config \"{selected}\"")) return;
        list.Active = selected;
        if (clear) _name = "";
        context.Changed();
    }

    private static void Load(ControlContext context, ConfigList list, string name)
    {
        var blocked = false;
        var problem = list.Store.Load(name, () => blocked = true);
        if (!Report(problem, blocked ? $"Loaded config \"{name}\". Protected lists were kept." : $"Loaded config \"{name}\"")) return;
        list.Active = name;
        context.Changed();
    }

    private static bool Report(string? problem, string success)
    {
        Notifications.Show(problem ?? success, problem is null ? NoticeKind.Success : NoticeKind.Error);
        return problem is null;
    }
}
