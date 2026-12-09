using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Configs;

/// <summary>
/// Config codes for the developer's settings: what goes in (no
/// <see cref="NotSharedAttribute"/> rows, key binds only if asked), reading a
/// code or the plain JSON older versions exported, a preview of what it would
/// change, and applying it (every value kept in range, unknown names skipped).
/// <para>Codes are versionless by design: they carry only setting names and
/// values, so a code can be pasted into any menu that has those members.
/// Named config files written by <see cref="ConfigStore"/> carry
/// <see cref="LaniakeaOptions.SettingsVersion"/> and go through
/// <see cref="LaniakeaOptions.OnMigrate"/> when they are older.</para>
/// </summary>
internal sealed class ConfigSharing(Func<IEnumerable<Row>> rows, string appId, ChangeTracker? changes = null)
{
    /// <summary>The stable id new codes carry (the identity's, or one from the title).</summary>
    public string AppId { get; } = appId;

    public string ToCode(bool includeKeys) =>
        ShareCode.EncodeFor(ShareCode.ConfigPrefix, AppId, SettingsJson.Write(Shared(includeKeys), hotkeys: includeKeys));

    /// <summary>The prefix/id pair a code for this app carries.</summary>
    public IReadOnlyList<(string Prefix, string AppId)> Accepted(string prefix) => [(prefix, AppId)];

    /// <summary>Reads a code, or an older export's JSON. Null and the settings, or what is wrong. Never throws.</summary>
    public string? Read(string? text, out JsonObject settings)
    {
        settings = [];
        var trimmed = text?.Trim() ?? "";
        if (!trimmed.StartsWith('{')) return ShareCode.DecodeAny(Accepted(ShareCode.ConfigPrefix), theme: false, trimmed, out settings);
        if (trimmed.Length > ShareCode.MaxCodeLength) return "That config is too long (over 64 KB).";
        try
        {
            if (JsonNode.Parse(trimmed) is not JsonObject { } document || document["settings"] is not JsonObject found)
                return "That isn't a config.";
            document.Remove("settings");
            settings = found;
            return null;
        }
        catch (JsonException)
        {
            return "That isn't a config.";
        }
    }

    /// <summary>The labels of the rows <paramref name="settings"/> would change.</summary>
    public List<string> Preview(JsonObject settings)
    {
        var changed = new List<string>();
        foreach (var row in Shared(includeKeys: true))
        {
            var member = row.Member!;
            if (!(settings.TryGetPropertyValue(member.SavedName, out var incoming) || settings.TryGetPropertyValue(member.Name, out incoming)))
                continue;
            if (!JsonNode.DeepEquals(row.Control.Save(member), incoming)) changed.Add(row.Label);
        }

        return changed;
    }

    /// <summary>Puts the settings in (on the menu's thread). Returns how many settings were read.</summary>
    public int Apply(JsonObject settings)
    {
        var read = SettingsJson.Read(Shared(includeKeys: true), settings);
        changes?.CheckAndSettle(ChangeReason.Config);
        return read;
    }

    private IEnumerable<Row> Shared(bool includeKeys) => rows().Where(row =>
        row.Saved && row.Member!.Shared && row.Member.Persisted && (includeKeys || !IsKey(row)));

    private static bool IsKey(Row row) => row.Control is KeybindControl or BindControl || row.Member!.Type == typeof(Key);
}
