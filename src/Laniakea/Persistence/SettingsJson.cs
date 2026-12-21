using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>Rows to and from a JSON object keyed by member name. Shared by the settings file and configs.</summary>
internal static class SettingsJson
{
    public static JsonObject Write(IEnumerable<Row> rows, bool hotkeys = true, bool shareLists = false)
    {
        var json = new JsonObject();
        var transfer = shareLists ? (hotkeys ? ListTransfer.Code : ListTransfer.CodeWithoutKeys) : ListTransfer.Disk;
        // A row of a nested object set to null has no value: it is left out, and loading keeps the default.
        foreach (var row in rows.Where(r => r.Saved && r.Member!.Persisted && r.Member.TargetOrNull is not null))
        {
            var member = row.Member!;
            if (row.Control is not IListTransfer list || !list.Protects(transfer))
                json[member.SavedName] = row.Control.Save(member);
            else
                try { json[member.SavedName] = list.ExternalJson(member, transfer); }
                catch (IOException) when (shareLists)
                {
                    // Unknown serializers must not get a second unfiltered chance.
                }
        }
        // A hotkey is saved even for a [NotSaved] row: only its value stays out (NotSavedAttribute).
        foreach (var row in rows.Where(r => hotkeys && r.Hotkey is not null && r.Member is not null))
            json[Hotkey.JsonName(row.Member!.SavedName)] = row.Hotkey!.Key.ToString();
        return json;
    }

    /// <summary>Puts every entry that fits back; returns how many did. Missing or unreadable entries keep their value.</summary>
    public static int Read(IEnumerable<Row> rows, JsonObject saved, ChangeTracker? configHistory = null,
        Action? blockedLiveConfigList = null)
    {
        var loaded = 0;
        foreach (var row in rows.Where(r => r.Saved && r.Member!.Persisted && r.Member.TargetOrNull is not null))
        {
            if (!Find(saved, row.Member!, "", out var json)) continue;
            if (json is not null && row.Control is IListTransfer list && (list.Protects(ListTransfer.Disk)
                || (blockedLiveConfigList is not null && list.Protects(ListTransfer.CodeWithoutKeys) && list.LacksKeys(json))))
            {
                if (blockedLiveConfigList is not null)
                {
                    // A config must not replace live transient fields. There
                    // is no stable item identity to safely merge them. Nor may
                    // a config without the items' keys (an older file, or one
                    // edited by hand) reset their keybinds, as a code can't.
                    configHistory?.UseListBeforeConfig(row, configHistory.CaptureListBeforeConfig(row));
                    blockedLiveConfigList();
                    continue;
                }
                if (list.TryLoadDisk(row.Member!, json)) loaded++;
                continue;
            }
            var before = json is not null ? configHistory?.CaptureListBeforeConfig(row) : null;
            if (!row.Control.Load(row.Member!, json)) continue;
            configHistory?.UseListBeforeConfig(row, before);
            loaded++;
        }
        foreach (var row in rows.Where(r => r.Hotkey is not null && r.Member is not null))
            if (Find(saved, row.Member!, Hotkey.JsonName(""), out var json)
                && json?.GetValueKind() == System.Text.Json.JsonValueKind.String
                && Enum.TryParse<Key>(json.GetValue<string>(), out var key) && Enum.IsDefined(key) && row.Hotkey!.Accepts(key))
            {
                row.Hotkey!.Key = key;
                loaded++;
            }
        return loaded;
    }

    // Under the saved name, else under the member's own name (a file from before [SavedAs] was added).
    internal static bool Find(JsonObject saved, MemberBinding member, string suffix, out JsonNode? json) =>
        saved.TryGetPropertyValue(member.SavedName + suffix, out json)
        || (member.SavedName != member.Name && saved.TryGetPropertyValue(member.Name + suffix, out json));
}
