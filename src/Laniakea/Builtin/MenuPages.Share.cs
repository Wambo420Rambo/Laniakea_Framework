using System.Text.Json.Nodes;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Builtin;

// Config and theme codes: Export, Import (with a preview first), Share theme.
internal sealed partial class MenuPages
{
    private const int SummaryNames = 4;
    private readonly ConfigSharing _sharing;
    private JsonObject? _pendingImport;
    private string _importSummary = "";

    /// <summary>The Theme page's saved rows (set once the menu is built), for theme codes.</summary>
    internal Func<IEnumerable<Row>> ThemeRows { get; set; } = () => [];

    private void CopyConfigCode()
    {
        Clipboard.SetText(_sharing.ToCode(ShareKeys));
        Host.Notifications.Show(ShareKeys ? "Config code copied, with your key binds" : "Config code copied", NoticeKind.Success);
    }

    private void ReadConfigCode()
    {
        _pendingImport = null;
        if (_sharing.Read(Clipboard.GetText(), out var settings) is { } problem)
        {
            Host.Notifications.Show(problem, NoticeKind.Error);
            return;
        }

        var changes = _sharing.Preview(settings);
        if (changes.Count == 0)
        {
            Host.Notifications.Show("That code is the same as your settings.", NoticeKind.Info);
            return;
        }

        _importSummary = string.Join(", ", changes.Take(SummaryNames))
            + (changes.Count > SummaryNames ? $" and {changes.Count - SummaryNames} more" : "");
        _pendingImport = settings;
    }

    private void ApplyConfigCode()
    {
        if (_pendingImport is not { } settings) return;
        _pendingImport = null;
        _sharing.Apply(settings);
        Configs.Active = "";
        Host.Notifications.Show("Code applied (Ctrl+Z undoes it)", NoticeKind.Success);
    }

    private void CopyThemeCode()
    {
        Clipboard.SetText(ShareCode.EncodeFor(ShareCode.ThemePrefix, _sharing.AppId, SettingsJson.Write(SharedThemeRows(), hotkeys: false)));
        Host.Notifications.Show("Theme code copied", NoticeKind.Success);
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
