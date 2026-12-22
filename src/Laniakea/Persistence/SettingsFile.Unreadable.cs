using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;

namespace Laniakea.Persistence;

internal sealed partial class SettingsFile
{
    private sealed record Unreadable(Row Row, string Key, JsonNode? Original, JsonNode? Baseline, bool Protected, bool HasBaseline, bool Hotkey);
    private readonly List<Unreadable> _unreadable = [];

    // Keep only failed entries, never the entire file. Compare the canonical
    // disk representation so in-place edits to a list are detected as well.
    // Each left-out key is logged once a session, not on every save.
    private readonly HashSet<string> _leftOut = new(StringComparer.Ordinal);

    /// <summary>Told the key of a value left out of the file because it can't be filtered safely.</summary>
    internal Action<string>? LeftOut { get; set; }

    private void ReportLeftOut(string key)
    {
        if (_leftOut.Add(key)) LeftOut?.Invoke(key);
    }

    private void RememberUnreadable(Row row, JsonNode? original, bool hotkey)
    {
        var key = row.Member!.SavedName;
        if (hotkey) key = Hotkey.JsonName(key);
        var restricted = !hotkey &&
            row.Control is IListTransfer list && list.Protects(ListTransfer.Disk);
        JsonNode? baseline = null;
        var hasBaseline = false;
        try
        {
            baseline = hotkey ? JsonValue.Create(row.Hotkey!.Key.ToString())
                : SettingsJson.Write([row], hotkeys: false)[key];
            hasBaseline = true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (!restricted)
            {
                _readOnly = true;
                LoadProblem = "An unreadable setting could not be preserved. Saving is disabled for this session.";
                return;
            }
            // An unfilterable default must not disable saving all other rows.
            // A later safely writable value can replace it; until then omit it.
        }
        _unreadable.Add(new(row, key, restricted ? null : original?.DeepClone(), baseline?.DeepClone(), restricted, hasBaseline, hotkey));
        if (changes is not null)
        {
            changes.Changed -= ForgetEditedUnreadable;
            changes.Changed += ForgetEditedUnreadable;
        }
        Values.Unreadable?.Invoke(key);
    }

    private void ForgetEditedUnreadable(SettingChange change)
    {
        if (change.Reason == ChangeReason.Load || _unreadable.Count == 0) return;
        // A second edit may revert to the old default before autosave runs.
        _unreadable.RemoveAll(item => item.Hotkey ? item.Row == change.HotkeyRow : item.Row == change.Row);
    }

    private void StopWatchingUnreadable()
    {
        if (changes is not null) changes.Changed -= ForgetEditedUnreadable;
    }

    private void RestoreUnreadable(string store, JsonObject section)
    {
        for (var i = _unreadable.Count - 1; i >= 0; i--)
        {
            var item = _unreadable[i];
            if (item.Row.Store != store) continue;
            if (section.TryGetPropertyValue(item.Key, out var current) && (!item.HasBaseline || !JsonNode.DeepEquals(current, item.Baseline)))
            {
                _unreadable.RemoveAt(i);
                continue;
            }
            // Never copy opaque data through a privacy filter: leave this one
            // value out, so the other settings are still saved.
            if (item.Protected)
            {
                section.Remove(item.Key);
                ReportLeftOut(item.Key);
                continue;
            }
            section[item.Key] = item.Original?.DeepClone();
        }
    }
}
