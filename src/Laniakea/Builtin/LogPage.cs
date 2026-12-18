using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Builtin;

/// <summary>The Log page (<see cref="LaniakeaOptions.LogPage"/>): the newest lines first, with Clear and Copy.</summary>
internal sealed class LogPage(LaniakeaLog log, SettingsFile file, Func<Host.MenuRuntime?> runtime, Func<LaniakeaBridge?> bridge)
{
    public const string Name = "Log";

    private readonly List<LogEntry> _lines = [];

    private bool _shortcuts, _shared, _showRaw;
    private string? _lastSettingsPath, _settingsPathLabel;

    public void Draw(Ui ui)
    {
        ui.Text("Settings storage", TextStyle.Body, ui.Theme.Ink);
        ui.Text(file.Status, TextStyle.Caption, file.Problem is not null || file.LoadProblem is not null ? ui.Theme.Danger : ui.Theme.Ink2);
        if (file.Path is { } path)
        {
            if (path != _lastSettingsPath)
            {
                _lastSettingsPath = path;
                _settingsPathLabel = SettingsLocationLabel(path, file.DataDirectoryRoot);
            }
            Line(ui, _settingsPathLabel!, ui.Theme.Ink2);
            if (ui.Button("Copy settings path") && MenuPages.CopyCode(() => path, Clipboard.TrySetText))
                Host.Notifications.Show("Copied the settings path", NoticeKind.Success);
        }
        else
            ui.Text("AutoSave is off. Changes are kept for this session only.", TextStyle.Caption, ui.Theme.Ink2);
        if (file.Problem is not null || file.LoadProblem is not null)
            ui.Text("Show the raw log for details. Review it before sharing.", TextStyle.Caption, ui.Theme.Danger);

        ui.Spacer(6f);
        ui.Text("Game connection", TextStyle.Body, ui.Theme.Ink);
        var link = bridge();
        if (link is not null)
        {
            ui.Text(link.Status, TextStyle.Caption, !link.IsAlive ? ui.Theme.Danger : !link.Connected ? ui.Theme.Ink2 : link.IsSyncing ? ui.Theme.Accent2 : ui.Theme.Ink);
            if (link.ConnectionHelp is { } help)
                ui.Text(help, TextStyle.Caption, ui.Theme.Ink2);
            if (ui.Button("Shared settings")) _shared = !_shared;
            if (_shared)
                foreach (var name in link.SharedSettings) Line(ui, name, ui.Theme.Ink2);
        }
        else
            ui.Text("No bridge is open. This is normal for a standalone menu.", TextStyle.Caption, ui.Theme.Ink2);

        if (ui.Button("Copy technical diagnostics") &&
            MenuPages.CopyCode(() => TechnicalDiagnostics(file, link), Clipboard.TrySetText))
            Host.Notifications.Show("Copied technical diagnostics", NoticeKind.Success);
        ui.Spacer(6f);
        if (ui.Button("Shortcuts")) _shortcuts = !_shortcuts;
        if (_shortcuts && runtime() is { } menu)
        {
            foreach (var entry in menu.Shortcuts)
                Line(ui, entry.Text, entry.Conflict ? ui.Theme.Danger : ui.Theme.Ink2);
        }
        else ui.Same();
        if (ui.Button("Copy raw log"))
        {
            log.CopyTo(_lines);
            if (MenuPages.CopyCode(() => string.Join(Environment.NewLine, _lines.Select(line => line.Line)), Clipboard.TrySetText))
                Host.Notifications.Show("Copied the log", NoticeKind.Success);
        }

        ui.Same();
        if (ui.Button("Clear")) log.Clear();
        ui.Spacer(6f);
        if (ui.Button(_showRaw ? "Hide raw log" : "Show raw log")) _showRaw = !_showRaw;
        if (!_showRaw) return;

        log.CopyTo(_lines);
        if (_lines.Count == 0) ui.Text("Nothing logged yet.", TextStyle.Caption, ui.Theme.Ink3);
        var t = ui.Theme;
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var line = _lines[i];
            Line(ui, line.Line, line.Level switch { LogLevel.Error => t.Danger, LogLevel.Warn => t.Accent2, _ => t.Ink2 });
        }
    }
    internal static string SettingsLocationLabel(string path, string? dataRoot = null) =>
        $"{StorageLocation(path, dataRoot)} · {SettingsPathLabel(path)}";

    internal static string StorageProblemNotice(SettingsFile file, bool load, string? logHint = null)
    {
        var problem = load ? "Settings could not be loaded." : "Settings could not be saved.";
        if (file.IsReadOnly) problem += " Changes will not be saved.";
        if (file.Path is { } path) problem += $" {SettingsLocationLabel(path, file.DataDirectoryRoot)}.";
        return logHint is null ? problem : $"{problem} {logHint}";
    }

    internal static string SettingsPathLabel(string path) =>
        string.Equals(Path.GetFileName(path), "settings.json", StringComparison.OrdinalIgnoreCase)
            ? "settings.json"
            : "Custom settings file";

    internal static string StorageLocation(string? path, string? dataRoot = null)
    {
        if (path is null) return "No file";
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (directory is null) return "Custom folder";

            if (dataRoot is not null && IsWithin(dataRoot, directory))
                return "Data directory";

            if (Path.GetRelativePath(AppContext.BaseDirectory, directory) == ".")
                return "App folder";

            var userData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(userData))
            {
                if (IsWithin(userData, directory))
                    return "Per-user app data";
            }
        }
        catch (Exception error) when (error is IOException or ArgumentException or NotSupportedException)
        {
            // Diagnostics must not expose malformed paths or fail while classifying them.
        }
        return "Custom folder";
    }

    private static bool IsWithin(string root, string directory)
    {
        var relative = Path.GetRelativePath(root, directory);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    // Safe to share: select only known categories. Do not copy raw statuses,
    // paths, values or messages, even if a future status happens to include them.
    internal static string TechnicalDiagnostics(SettingsFile file, LaniakeaBridge? bridge) =>
        $"Settings storage: {StorageCategory(file)} · {StorageLocation(file.Path, file.DataDirectoryRoot)}{Environment.NewLine}Game connection: {bridge?.DiagnosticSummary ?? "No bridge open"}";

    private static string StorageCategory(SettingsFile file) => file.Status switch
    {
        "Session only" => "Session only",
        "Read only" => "Read only",
        "Not saved" => "Not saved",
        "Changed" => "Changed",
        "Saving" => "Saving",
        "Old file broken" => "Old file broken",
        "Saved" => "Saved",
        "No file yet" => "No file yet",
        _ => "Unknown",
    };

    // Logs, diagnostics and hotkeys are data, not translation keys.
    private static void Line(Ui ui, string text, System.Numerics.Vector4 colour)
    {
        var line = ui.Next(Painter.MeasureLiteral(TextStyle.Caption, text).Y + 4f);
        ui.Painter.Literal(TextStyle.Caption, line, text, colour);
    }
}
