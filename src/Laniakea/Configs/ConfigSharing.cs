using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Configs;

/// <summary>
/// Config codes for the developer's settings: what goes in (no
/// <see cref="NotSharedAttribute"/> rows, key binds only if asked), reading a
/// code or the plain JSON older versions exported, a preview of what it would
/// change, and applying it (every value kept in range, unknown names skipped).
/// <para>Codes carry an app identifier and setting names and values.
/// They do not carry the settings file schema version.
/// Named config files written by <see cref="ConfigStore"/> carry
/// <see cref="LaniakeaOptions.SettingsVersion"/> and go through
/// <see cref="LaniakeaOptions.OnMigrate"/> when they are older.</para>
/// </summary>
internal sealed class ConfigSharing(Func<IEnumerable<Row>> rows, string appId, ChangeTracker? changes = null)
{
    /// <summary>The stable id new codes carry (the identity's, or one from the title).</summary>
    public string AppId { get; } = appId;
    public int Version { get; init; } = 1;
    public Func<JsonObject, int, JsonObject>? Migrate { get; init; }

    public string ToCode(bool includeKeys)
    {
        var settings = SettingsJson.Write(Shared(includeKeys), hotkeys: includeKeys, shareLists: true);
        if (settings.Count == 0)
            throw new InvalidOperationException("No shareable settings. Check the key bind option and sharing exclusions.");
        return ShareCode.EncodeFor(ShareCode.ConfigPrefix, AppId, settings);
    }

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
            if (JsonNode.Parse(trimmed, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject document) return "That isn't a config.";
            return Migration.ReadConfigSettings(document, Version, Migrate, out settings);
        }
        catch (JsonException)
        {
            return "That isn't a config.";
        }
    }

    internal sealed record Edit(Row Row, object? Value, bool IsKey, JsonNode? Canonical)
    {
        public string Label => (Row.Label.Length == 0 ? Row.Member!.Name : Row.Label) + (IsKey ? " (hotkey)" : "");
        internal JsonNode? Current() => IsKey ? JsonValue.Create(Row.Hotkey!.Key.ToString())
            : Row.Control.Save(Row.Member)?.DeepClone();

        internal bool StillCurrent(JsonNode? baseline) =>
            (IsKey || Row.Member!.TargetOrNull is not null) && JsonNode.DeepEquals(Current(), baseline);

        public bool ChangesValue => IsKey ? Row.Hotkey!.Key != (Key)Value!
            : !JsonNode.DeepEquals(Row.Control.Save(Row.Member), Canonical);

        internal string Describe(Host.LaniakeaContext context)
        {
            var name = context.Tr(Row.Label.Length > 0 ? Row.Label : Row.Member!.Name);
            if (IsKey) return $"{name} ({context.Tr("Hotkey")})  {Keys.Name(Row.Hotkey!.Key)} → {Keys.Name((Key)Value!)}";
            return $"{name}  {Summary(Row.Control.Save(Row.Member))} → {Summary(Canonical)}";
        }

        private static string Summary(JsonNode? node)
        {
            if (node is JsonArray array) return $"[{array.Count}]";
            if (node is JsonObject obj) return $"{{{obj.Count}}}";
            var text = (node?.ToString() ?? "null").ReplaceLineEndings(" ");
            return text.Length <= 80 ? text : text[..79] + "…";
        }

        public void Commit()
        {
            if (IsKey) Row.Hotkey!.Key = (Key)Value!;
            else
            {
                Row.Member!.Set(Value);
                if (Row.Control is VolumeControl) Row.Control.Sanitize(Row.Member);
            }
        }
    }

    // Preparation checks that the target still exists and decodes candidates.
    // The menu thread compares and commits them when applying the import.
    internal sealed record Import(IReadOnlyList<Edit> Edits, IReadOnlyList<Row> BlockedLists);

    internal Import Prepare(JsonObject settings)
    {
        var blockedLists = new List<Row>();
        var edits = new List<Edit>();
        foreach (var row in Shared(includeKeys: true))
        {
            var member = row.Member!;
            if (row.Saved && member.Persisted && member.TargetOrNull is not null && SettingsJson.Find(settings, member, "", out var json))
            {
                if (json is null)
                {
                    if (row.Control.AcceptsNull) edits.Add(new Edit(row, null, false, null)); // an explicit null is a value too
                }
                else if (row.Control is IListTransfer list &&
                    (list.Protects(ListTransfer.Code) || (list.Protects(ListTransfer.CodeWithoutKeys) && list.LacksKeys(json))))
                    blockedLists.Add(row); // a code without keys would reset the items' keybinds
                else if (row.Control.TryPrepare(json, out var value, out var normalized))
                    edits.Add(new Edit(row, value, false, normalized));
            }

            if (row.Hotkey is not null && SettingsJson.Find(settings, member, ".hotkey", out var node) &&
                node is JsonValue keyNode && keyNode.TryGetValue<string>(out var text) &&
                Enum.TryParse<Key>(text, out var key) && Enum.IsDefined(key) && row.Hotkey.Accepts(key))
                edits.Add(new Edit(row, key, true, node));
        }

        return new Import(edits, blockedLists);
    }

    public List<string> Preview(JsonObject settings) =>
        Prepare(settings).Edits.Where(edit => edit.ChangesValue).Select(edit => edit.Label).ToList();

    public int Apply(Import import)
    {
        if (changes is not null)
            foreach (var row in import.BlockedLists)
                changes.UseListBeforeConfig(row, changes.CaptureListBeforeConfig(row));
        var count = 0;
        foreach (var edit in import.Edits)
        {
            if (!edit.ChangesValue) continue;
            var before = edit.IsKey ? null : changes?.CaptureListBeforeConfig(edit.Row);
            edit.Commit();
            changes?.UseListBeforeConfig(edit.Row, before);
            count++;
        }

        if (count != 0) changes?.CheckAndSettle(ChangeReason.Config);
        return count;
    }

    // A [NotSaved] row's hotkey is still saved (NotSavedAttribute), so it is shared with keys too.
    private IEnumerable<Row> Shared(bool includeKeys) => rows().Where(row =>
        row.Member is { Shared: true } member &&
        ((row.Saved && member.Persisted && (includeKeys || !IsKey(row))) || (includeKeys && row.Hotkey is not null)));

    private static bool IsKey(Row row) => row.Control is KeybindControl or BindControl || ListProjection.IsKeyType(row.Member!.Type);
}
