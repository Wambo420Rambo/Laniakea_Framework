using System.Text.Json.Nodes;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Builtin;

// Config and theme codes: Export, Import (with a preview first), Share theme.
internal sealed partial class MenuPages
{
    private readonly ConfigSharing _sharing;
    private List<ConfigSharing.Edit>? _pendingImport;
    private string[] _importSummary = [];

    /// <summary>The Theme page's saved rows (set once the menu is built), for theme codes.</summary>
    internal Func<IEnumerable<Row>> ThemeRows { get; set; } = () => [];

    private void CopyConfigCode()
    {
        if (!CopyCode(() => _sharing.ToCode(ShareKeys), Clipboard.TrySetText)) return;
        Host.Notifications.Show(ShareKeys ? "Config code copied, with your key binds" : "Config code copied", NoticeKind.Success);
    }

    internal void ReadConfigCode(string code)
    {
        _pendingImport = null;
        _importSummary = [];
        if (_sharing.Read(code, out var settings) is { } problem)
        {
            Host.Notifications.Show(problem, NoticeKind.Error);
            return;
        }

        var edits = _sharing.Prepare(settings);
        if (edits.Count == 0)
        {
            Host.Notifications.Show("No valid settings match this menu.", NoticeKind.Error);
            return;
        }
        var changes = edits.Where(edit => edit.ChangesValue).ToList();
        if (changes.Count == 0)
        {
            Host.Notifications.Show("That code is the same as your settings.", NoticeKind.Info);
            return;
        }

        _importSummary = changes.Select(edit => edit.Describe(Host.LaniakeaContext.Current)).ToArray();
        _pendingImport = changes;
        if (settings.Count > edits.Count)
            Host.Notifications.Show($"Skipped {settings.Count - edits.Count} invalid or unknown entries.", NoticeKind.Info);
    }

    private void ApplyConfigCode()
    {
        if (_pendingImport is not { } settings) return;
        _pendingImport = null;
        if (_sharing.Apply(settings) == 0)
        {
            Host.Notifications.Show("No settings changed.", NoticeKind.Info);
            return;
        }
        Configs.Active = "";
        Host.Notifications.Show(_start.Has(MenuParts.Undo) ? "Code applied (Ctrl+Z undoes it)" : "Code applied", NoticeKind.Success);
    }

    private void CopyThemeCode()
    {
        if (!CopyCode(() => ShareCode.EncodeFor(ShareCode.ThemePrefix, _sharing.AppId, SettingsJson.Write(SharedThemeRows(), hotkeys: false)), Clipboard.TrySetText)) return;
        Host.Notifications.Show("Theme code copied", NoticeKind.Success);
    }

    internal static bool CopyCode(Func<string> encode, Func<string, bool> copy)
    {
        try
        {
            if (copy(encode())) return true;
            Host.Notifications.Show("Clipboard unavailable. Nothing copied.", NoticeKind.Error);
        }
        catch (InvalidOperationException error)
        {
            Host.Notifications.Show(error.Message, NoticeKind.Error);
        }
        return false;
    }

    private void PasteThemeCode()
    {
        if (ShareCode.DecodeAny(_sharing.Accepted(ShareCode.ThemePrefix), theme: true, Clipboard.GetText(), out var theme) is { } problem)
        {
            Host.Notifications.Show(problem, NoticeKind.Error);
            return;
        }

        if (SettingsJson.Read(SharedThemeRows(), theme) == 0)
        {
            Host.Notifications.Show("Nothing in that code fits this theme page.", NoticeKind.Error);
            return;
        }

        _lastPreset = Preset; // the code's accent wins over its preset's
        Host.Notifications.Show("Theme applied", NoticeKind.Success);
    }

    private IEnumerable<Row> SharedThemeRows() => ThemeRows().Where(row => row.Saved && row.Member!.Shared);
}
