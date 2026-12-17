using Laniakea.Rendering;

namespace Laniakea.Builtin;

/// <summary>The Log page (<see cref="LaniakeaOptions.LogPage"/>): the newest lines first, with Clear and Copy.</summary>
internal sealed class LogPage(LaniakeaLog log, Func<Host.MenuRuntime?> runtime, Func<LaniakeaBridge?> bridge)
{
    public const string Name = "Log";

    private readonly List<LogEntry> _lines = [];

    private bool _shortcuts, _shared;

    public void Draw(Ui ui)
    {
        if (bridge() is { } link)
        {
            ui.Text(link.Status, TextStyle.Caption, !link.Connected ? ui.Theme.Danger : link.IsSyncing ? ui.Theme.Accent2 : ui.Theme.Ink);
            if (link.ConnectionHelp is { } help)
                ui.Text(help, TextStyle.Caption, ui.Theme.Ink2);
            if (ui.Button("Copy technical diagnostics") &&
                MenuPages.CopyCode(() => link.DiagnosticSummary, Clipboard.TrySetText))
                Host.Notifications.Show("Copied technical diagnostics", NoticeKind.Success);
            if (ui.Button("Shared settings")) _shared = !_shared;
            if (_shared)
                foreach (var name in link.SharedSettings) Line(ui, name, ui.Theme.Ink2);
        }
        if (ui.Button("Shortcuts")) _shortcuts = !_shortcuts;
        if (_shortcuts && runtime() is { } menu)
        {
            foreach (var entry in menu.Shortcuts)
                Line(ui, entry.Text, entry.Conflict ? ui.Theme.Danger : ui.Theme.Ink2);
        }
        else ui.Same();
        if (ui.Button("Copy all"))
        {
            log.CopyTo(_lines);
            if (MenuPages.CopyCode(() => string.Join(Environment.NewLine, _lines.Select(line => line.Line)), Clipboard.TrySetText))
                Host.Notifications.Show("Copied the log", NoticeKind.Success);
        }

        ui.Same();
        if (ui.Button("Clear")) log.Clear();
        ui.Spacer(6f);

        log.CopyTo(_lines);
        if (_lines.Count == 0) ui.Text("Nothing logged yet.", TextStyle.Caption, ui.Theme.Ink3);
        var t = ui.Theme;
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var line = _lines[i];
            Line(ui, line.Line, line.Level switch { LogLevel.Error => t.Danger, LogLevel.Warn => t.Accent2, _ => t.Ink2 });
        }
    }
    // Logs, diagnostics and hotkeys are data, not translation keys.
    private static void Line(Ui ui, string text, System.Numerics.Vector4 colour)
    {
        var line = ui.Next(Painter.MeasureLiteral(TextStyle.Caption, text).Y + 4f);
        ui.Painter.Literal(TextStyle.Caption, line, text, colour);
    }
}
