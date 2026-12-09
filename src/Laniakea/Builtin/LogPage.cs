using Laniakea.Rendering;

namespace Laniakea.Builtin;

/// <summary>The Log page (<see cref="LaniakeaOptions.LogPage"/>): the newest lines first, with Clear and Copy.</summary>
internal sealed class LogPage(LaniakeaLog log)
{
    public const string Name = "Log";

    private readonly List<LogEntry> _lines = [];

    public void Draw(Ui ui)
    {
        if (ui.Button("Copy all"))
        {
            log.CopyTo(_lines);
            Clipboard.SetText(string.Join(Environment.NewLine, _lines.Select(line => line.Line)));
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
            ui.Text(line.Line, TextStyle.Caption, line.Level switch { LogLevel.Error => t.Danger, LogLevel.Warn => t.Accent2, _ => t.Ink2 });
        }
    }
}
