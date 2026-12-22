using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>Rows to and from a JSON object keyed by member name. Shared by the settings file and configs.</summary>
internal static class SettingsJson
{
    /// <param name="leftOut">For the settings file: a value that can't be filtered safely is left
    /// out and named here, so the other settings are still saved. Without it the write fails.</param>
    public static JsonObject Write(IEnumerable<Row> rows, bool hotkeys = true, bool shareLists = false,
        Action<string>? leftOut = null)
    {
        var json = new JsonObject();
        var transfer = shareLists ? (hotkeys ? ListTransfer.Code : ListTransfer.CodeWithoutKeys) : ListTransfer.Disk;
        // A row of a nested object set to null has no value: it is left out, and loading keeps the default.
        foreach (var row in rows.Where(r => r.Saved && r.Member!.Persisted && r.Member.TargetOrNull is not null))
        {
            var member = row.Member!;
            JsonNode? value;
            if (row.Control is IListTransfer list && list.Protects(transfer))
            {
                try { value = list.ExternalJson(member, transfer); }
                catch (IOException) when (shareLists) { continue; }
                catch (IOException) when (leftOut is not null)
                {
                    leftOut(member.SavedName);
                    continue;
                }
            }
            else value = row.Control.Save(member);
            if (!shareLists || value is not null || row.Control.AcceptsNull)
                json[member.SavedName] = value;
        }
        // A hotkey is saved even for a [NotSaved] row: only its value stays out (NotSavedAttribute).
        foreach (var row in rows.Where(r => hotkeys && r.Hotkey is not null && r.Member is not null))
            json[Hotkey.JsonName(row.Member!.SavedName)] = row.Hotkey!.Key.ToString();
        return json;
    }

    /// <summary>Puts every entry that fits back; returns how many did. Missing or unreadable entries keep their value.</summary>
    public static int Read(IEnumerable<Row> rows, JsonObject saved, ChangeTracker? configHistory = null,
        Action? blockedLiveConfigList = null, Action<Row, JsonNode?, bool>? unreadable = null)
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
                else unreadable?.Invoke(row, json, false);
                continue;
            }
            var before = json is not null ? configHistory?.CaptureListBeforeConfig(row) : null;
            if (!row.Control.Load(row.Member!, json))
            {
                unreadable?.Invoke(row, json, false);
                continue;
            }
            configHistory?.UseListBeforeConfig(row, before);
            loaded++;
        }
        foreach (var row in rows.Where(r => r.Hotkey is not null && r.Member is not null))
        {
            if (!Find(saved, row.Member!, Hotkey.JsonName(""), out var json)) continue;
            if (json?.GetValueKind() == System.Text.Json.JsonValueKind.String
                && Enum.TryParse<Key>(json.GetValue<string>(), out var key) && Enum.IsDefined(key) && row.Hotkey!.Accepts(key))
            {
                row.Hotkey!.Key = key;
                loaded++;
            }
            else unreadable?.Invoke(row, json, true);
        }
        return loaded;
    }

    // Under the saved name, else under the member's own name (a file from before [SavedAs] was added).
    internal static bool Find(JsonObject saved, MemberBinding member, string suffix, out JsonNode? json) =>
        saved.TryGetPropertyValue(member.SavedName + suffix, out json)
        || (member.SavedName != member.Name && saved.TryGetPropertyValue(member.Name + suffix, out json));
}
