using Laniakea.Bridge;
using Laniakea.Builtin;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea;

/// <summary>
/// The settings a game sees over the bridge, and the changes it may ask for:
/// the developer's saved, persisted, shared values. Laniakea UI's own Theme/Configs
/// rows and <c>[NotShared]</c> / <c>[NotSaved]</c> members stay out.
/// </summary>
internal sealed class GameSettings(MenuSetup setup, Action changed)
{
    private readonly SharedRows _shared = BuildIndex(setup.Model.AllRows);

    private sealed record Entry(string Name, Row Row);
    private sealed record SharedRows(Entry[] Entries, Dictionary<Row, string> ByRow, Dictionary<string, Row> ByName, int NotSharedCount);

    private static bool Includes(Row row) => row is
    {
        Store: Rows.UserStore,
        Saved: true,
        Member: { IsMethod: false, Problem: null, Persisted: true, Shared: true },
    };

    // Keep every unambiguous member path (even when it has a persistence alias).
    // Only hidden members require distinct SavedAs names; a conflicting name
    // must not accidentally select a different member for read, write or change.
    private static SharedRows BuildIndex(IReadOnlyList<Row> rows)
    {
        var settings = rows.Where(Includes).ToArray();
        var counts = settings.GroupBy(row => row.Member!.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var candidates = new List<Entry>();
        foreach (var row in settings)
        {
            var member = row.Member!;
            var name = counts[member.Name] == 1 ? member.Name : member.SavedName;
            if (!LineFramer.ValidName(name) || counts[member.Name] > 1 && counts.ContainsKey(name)) continue;
            candidates.Add(new Entry(name, row));
        }
        var unique = candidates.GroupBy(item => item.Name, StringComparer.Ordinal)
            .Where(group => group.Count() == 1).Select(group => group.First()).ToArray();
        return new SharedRows(unique, unique.ToDictionary(item => item.Row, item => item.Name),
            unique.ToDictionary(item => item.Name, item => item.Row, StringComparer.Ordinal), settings.Length - unique.Length);
    }

    internal int NotSharedCount => _shared.NotSharedCount;

    // Same index as the handshake. Do not fetch or log values for diagnostics.
    internal string[] Describe() => _shared.Entries
        .Select(item => $"{item.Name}  ·  {TypeNames.Friendly(item.Row.Member!.Type)}").ToArray();

    internal string? NameFor(SettingChange change) =>
        change.Row is { Member: { } member } row && member.Name == change.Name &&
            _shared.ByRow.TryGetValue(row, out var name) ? name : null;

    internal bool TryWireValue(Row row, out string name, out object? value)
    {
        name = "";
        value = null;
        if (!_shared.ByRow.TryGetValue(row, out var wireName) || row.Member is not { } binding)
            return false;
        name = wireName;
        // Use the declared collection metadata even when the runtime object
        // is an array or List<T> with no separate Native AOT registration.
        try
        {
            if (binding.TargetOrNull is null)
            {
                name = ""; // a missing card is not a serialization failure
                return false;
            }
            if (row.Control is IListTransfer list && (list.Protects(ListTransfer.Bridge) ||
                binding.Type != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(binding.Type)))
            {
                if (!list.TryBridgeText(binding, LineFramer.MaxLineBytes, out var text)) return false;
                value = text;
            }
            else value = binding.Get();
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A broken setting is skipped, not allowed to abort the handshake.
            // Its getter or converter's exception may contain a private value.
            return false;
        }
    }

    // A resync's cursor is a stable shared-row index, even if a nested owner
    // is absent in this part. Never evaluate already visited slots again.
    internal IEnumerable<BridgeSetting> SlotsFrom(int first)
    {
        for (var index = first; index < _shared.Entries.Length; index++)
        {
            var entry = _shared.Entries[index];
            yield return TryWireValue(entry.Row, out var name, out var value)
                ? new(entry.Name, value) : new(entry.Name, null, Available: false, Failed: name.Length != 0);
        }
    }

    /// <summary>Menu thread: a setting the game asked to change, as text. Null when it was applied, else why not.</summary>
    public string? Put(string name, string text)
    {
        if (!_shared.ByName.TryGetValue(name, out var row))
            return "the menu has no setting the game can change with that name";
        var binding = row.Member!;
        if (binding.TargetOrNull is null) return "its nested settings object is null";
        if (!row.Enabled)
            return "it is locked in the menu right now (its EnableIf, or its section's, is false), so the game can't change it either";
        if (row.Control is IListTransfer list && list.Protects(ListTransfer.Bridge))
            return ListProjection.LocalOnly;
        if (!BridgeText.TryParse(binding.Type, text, out var value))
            return $"\"{LineFramer.Preview(text)}\" isn't {TypeNames.WithArticle(TypeNames.Friendly(binding.Type))}";
        if (SaveProblem(binding.Type, value) is { } problem)
            return problem;
        binding.Set(value);
        row.Control.Sanitize(binding);
        if (setup.Changes.CheckAndSettle(ChangeReason.Game, [row]).Count != 0) changed();
        return null;
    }

    // JSON has no NaN or infinity: one such number in a setting would stop every
    // later save. The settings file's own writer finds one at any depth of a value.
    private static string? SaveProblem(Type type, object? value)
    {
        const string nonFinite = "it has a number that is NaN or infinite, which can't be saved";
        switch (value)
        {
            case null or string or bool or Enum or char or sbyte or byte or short or ushort or int or uint or long or ulong or decimal or DateTime: return null;
            case float number: return float.IsFinite(number) ? null : nonFinite;
            case double number: return double.IsFinite(number) ? null : nonFinite;
        }

        try
        {
            BoundedJson.Validate(value, ValueJson.Options.GetTypeInfo(type), LineFramer.MaxLineBytes);
            return null;
        }
        catch (ArgumentException)
        {
            return nonFinite; // what Utf8JsonWriter throws for such a number
        }
        catch (InvalidDataException)
        {
            return "its saved JSON exceeds the bridge's line limit";
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return "it can't be serialized safely for saving";
        }
    }
}
