using System.Collections;
using System.Text.Json.Nodes;

namespace Laniakea.Model;

// Settling the lists that hold an edited item row (audit N9, review V8).
internal sealed partial class ChangeTracker
{
    // A list item's row reports its edit itself. Once the check is over, a list holding it
    // that this check didn't report takes the new state as its baseline, so a later full
    // check doesn't report the whole list a second time. Only if nothing else in the list
    // changed: an item added or edited straight in the object, past Set and the item rows,
    // stays unsettled, and the next full check reports it. A list this check did report has
    // its own old snapshot (for undo) and is left as it is.
    private List<SettingChange> SettleOwners(List<SettingChange> changes)
    {
        Dictionary<Row, List<(object? Item, string[] Path)>>? edits = null;
        HashSet<Row>? reported = null;
        foreach (var change in changes)
            for (Row? child = change.Row, owner = child?.OwningList; owner is not null; child = owner, owner = owner.OwningList)
            {
                reported ??= [.. changes.Where(c => c.Row is not null).Select(c => c.Row!)];
                if (reported.Contains(owner) || child!.Member is not { } member) break;
                edits ??= new(ReferenceEqualityComparer.Instance);
                if (!edits.TryGetValue(owner, out var list)) edits[owner] = list = [];
                list.Add((member.RootOrNull, member.JsonPath));
            }

        if (edits is null) return changes;
        var decided = new Dictionary<Row, bool>(ReferenceEqualityComparer.Instance);
        foreach (var change in changes)
            for (var owner = change.Row?.OwningList; owner is not null && edits.TryGetValue(owner, out var edited); owner = owner.OwningList)
            {
                if (!decided.TryGetValue(owner, out var settle))
                {
                    decided[owner] = settle = OnlyEdited(owner, edited);
                    if (settle && _slots.TryGetValue(owner, out var slot)) slot.Refresh(out _, out _);
                }

                if (!settle) break; // an outer list hides an unsettled inner one's other changes
            }

        return changes;
    }

    // True if the list differs from its baseline only in the edited members of its items.
    private bool OnlyEdited(Row owner, List<(object? Item, string[] Path)> edits)
    {
        if (!_slots.TryGetValue(owner, out var slot) || slot.CurrentSnapshot?.Json is not { } json ||
            owner.Member?.Get() is not IList live || !slot.SameMembership(live) || JsonNode.Parse(json) is not JsonArray before ||
            owner.Control.Save(owner.Member) is not JsonArray now ||
            before.Count != now.Count || now.Count != live.Count)
            return false;

        for (var i = 0; i < now.Count; i++)
        {
            var item = live[i];
            foreach (var edit in edits)
                if (ReferenceEquals(edit.Item, item) && !CopyEdited(before[i], now[i], edit.Path)) return false;
            if (!JsonNode.DeepEquals(before[i], now[i])) return false;
        }

        return true;
    }

    // Replace only the reported leaf in the detached baseline. A sibling changed directly
    // by app code must still differ, even when both leaves live under one nested object.
    private static bool CopyEdited(JsonNode? before, JsonNode? now, string[] path)
    {
        for (var i = 0; i < path.Length; i++)
        {
            if (before is not JsonObject old || now is not JsonObject current ||
                !old.TryGetPropertyValue(path[i], out var previous) || !current.TryGetPropertyValue(path[i], out var value))
                return false;
            if (i == path.Length - 1) old[path[i]] = value?.DeepClone();
            else (before, now) = (previous, value);
        }
        return true;
    }
}
