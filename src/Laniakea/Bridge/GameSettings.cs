using Laniakea.Bridge;
using Laniakea.Builtin;
using Laniakea.Model;

namespace Laniakea;

/// <summary>
/// The settings a game sees over the bridge, and the changes it may ask for:
/// the developer's saved, persisted, shared values. Laniakea UI's own Theme/Configs
/// rows and <c>[NotShared]</c> / <c>[NotSaved]</c> members stay out.
/// </summary>
internal sealed class GameSettings(MenuSetup setup, Action changed)
{
    public static bool Includes(Row? row) => row is
    {
        Store: Rows.UserStore,
        Saved: true,
        Member: { IsMethod: false, Problem: null, Persisted: true, Shared: true },
    };

    // Same filter as the handshake. Do not fetch or log the values for diagnostics.
    internal string[] Describe() => setup.Model.AllRows.Where(Includes)
        .Select(row => $"{row.Member!.Name}  ·  {TypeNames.Friendly(row.Member.Type)}")
        .Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Every setting the game can read, once per name.</summary>
    public IEnumerable<(string Name, object? Value)> All()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in setup.Model.AllRows)
            if (Includes(row) && seen.Add(row.Member!.Name))
                yield return (row.Member.Name, row.Member.Get());
    }

    /// <summary>Menu thread: a setting the game asked to change, as text. Null when it was applied, else why not.</summary>
    public string? Put(string name, string text)
    {
        var rows = setup.Model.RowsOf(name).Where(Includes).ToList();
        if (rows.Count == 0) return "the menu has no setting the game can change with that name";
        // A row the menu shows as locked (EnableIf false) is locked for the game too
        // (owner decision 2026-12-08): otherwise the menu's own guard could be
        // bypassed and the value change while it looks frozen.
        if (!rows.Any(row => row.Enabled))
            return "it is locked in the menu right now (its EnableIf, or its section's, is false), so the game can't change it either";
        var binding = rows[0].Member!;
        if (!BridgeText.TryParse(binding.Type, text, out var value))
            return $"\"{text}\" isn't {TypeNames.WithArticle(TypeNames.Friendly(binding.Type))}";
        if (binding.Target is null) return "its nested settings object is null";
        binding.Set(value);
        foreach (var row in rows)
            row.Control.Sanitize(row.Member!);
        if (setup.Changes.CheckAndSettle(ChangeReason.Game, rows).Count != 0) changed();
        return null;
    }
}
