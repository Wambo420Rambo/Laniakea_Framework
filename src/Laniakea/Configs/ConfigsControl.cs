using System.Globalization;
using System.Text.Json.Nodes;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Configs;

/// <summary>
/// The Configs card: a name box with Save, then one line per saved config
/// with load-at-start, a hotkey, Load, Save (overwrite) and Delete (asks once).
/// The active config is marked.
/// </summary>
internal sealed partial class ConfigsControl : Control<ConfigList>
{
    private const float Top = 30f;          // below the compact card heading
    private const float FieldHeight = 28f;
    private const float LineHeight = 38f;
    private const float Gap = 8f;
    private const long ArmMilliseconds = 3000;
    private const float KeyWidth = 58f;

    private string _name = "";
    private string? _armed, _deleteRevision;
    private long _armedUntil;

    public override bool Wide => true;

    public override float Height(Theme theme) => Top + FieldHeight + 14f + LineHeight * Math.Max(1, _count) + 4f;

    private int _count;

    public override void Draw(ControlContext context, ref ConfigList value)
    {
        var configs = value.Store.List();
        _count = configs.Count;
        var bounds = context.Bounds;
        var theme = context.Theme;

        // Name + Save.
        var field = new Rect(bounds.X, bounds.Y + Top, bounds.W - 70f - Gap, FieldHeight);
        context.TextField(field, ref _name, "New config name", ConfigStore.MaxNameLength, "name");
        var save = new Rect(field.Right + Gap, field.Y, 70f, FieldHeight);
        if (ButtonView.Draw(context, save, "Save", "save", ButtonStyle.Accent, onRelease: true))
            Save(context, value, _name, clear: true);

        var y = field.Bottom + 14f;
        if (configs.Count == 0)
        {
            context.Painter.Text(TextStyle.Caption, new Rect(bounds.X, y, bounds.W, LineHeight),
                "No configs yet. Type a name and press Save.", theme.Ink3);
            return;
        }

        if (_armed is not null && Environment.TickCount64 > _armedUntil) _armed = null;
        foreach (var config in configs)
        {
            DrawLine(context, value, config, new Rect(bounds.X, y, bounds.W, LineHeight - 6f));
            y += LineHeight;
        }
    }

    // The words and ids of one config's line, made once per config (not every frame).
    private sealed record LineTexts(string Date, string ActiveDate, string LoadId, string SaveId, string DeleteId, string KeyId, string StartId);

    private readonly Dictionary<ConfigEntry, LineTexts> _texts = [];
    private int _language;

    private LineTexts TextsFor(ControlContext context, ConfigEntry config)
    {
        if (_language != context.App.LanguageVersion)
        {
            _language = context.App.LanguageVersion;
            _texts.Clear();
        }
        if (_texts.TryGetValue(config, out var texts)) return texts;
        if (_texts.Count > 256) _texts.Clear();
        var date = config.Saved.ToString("d MMM, HH:mm", context.App.DisplayCulture);
        var part = "." + config.Name;
        return _texts[config] = new LineTexts(date, context.App.Tr("Active") + " · " + date, "load" + part, "save" + part, "delete" + part, context.Id + ".key" + part, "start" + part);
    }

    private void DrawLine(ControlContext context, ConfigList list, ConfigEntry config, Rect line)
    {
        var theme = context.Theme;
        var painter = context.Painter;
        var active = string.Equals(config.Name, list.Active, StringComparison.OrdinalIgnoreCase);
        painter.Fill(line, active ? theme.AccentTint : theme.Hover, theme.FrameRadius);
        painter.Border(line, active ? theme.AccentLine : theme.Line, theme.FrameRadius);
        if (active)
            painter.Fill(new Rect(line.X, line.Center.Y - 8f, 2f, 16f), theme.Accent, 1f);

        const float ButtonHeight = 22f;
        var by = line.Center.Y - ButtonHeight * 0.5f;
        var delete = new Rect(line.Right - 6f - ButtonHeight, by, ButtonHeight, ButtonHeight);
        var armed = _armed == config.Name;
        if (armed) delete = delete with { X = delete.Right - 52f, W = 52f };
        var overwrite = new Rect(delete.X - 6f - 44f, by, 44f, ButtonHeight);
        var load = new Rect(overwrite.X - 6f - 48f, by, 48f, ButtonHeight);
        var chip = new Rect(load.X - 6f - KeyWidth, by, KeyWidth, ButtonHeight);
        var start = new Rect(chip.X - 6f - ButtonHeight, by, ButtonHeight, ButtonHeight);

        var textX = line.X + 12f;
        var texts = TextsFor(context, config);
        painter.Literal(TextStyle.Body, new Rect(textX, line.Y + 2f, start.X - textX - 8f, line.H * 0.5f), config.Name, theme.Ink);
        painter.Literal(TextStyle.Caption, new Rect(textX, line.Center.Y, start.X - textX - 8f, line.H * 0.5f - 2f),
            active ? texts.ActiveDate : texts.Date, active ? theme.Accent2 : theme.Ink3);

        DrawStart(context, list, config.Name, start, texts.StartId);
        DrawKey(context, list, config.Name, chip, texts.KeyId);
        if (ButtonView.Draw(context, load, "Load", texts.LoadId, active ? ButtonStyle.Plain : ButtonStyle.Accent))
            Load(context, list, config.Name);
        if (ButtonView.Draw(context, overwrite, "Save", texts.SaveId, ButtonStyle.Plain, onRelease: true))
            Save(context, list, config.Name, clear: false);
        if (ButtonView.Draw(context, delete, armed ? "Delete" : "×", texts.DeleteId, armed ? ButtonStyle.Danger : ButtonStyle.Plain, onRelease: true))
        {
            if (!armed)
            {
                try { _deleteRevision = list.Store.Revision(config.Name); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    _armed = null;
                    Notifications.Show(error.Message, NoticeKind.Error);
                    return;
                }
                _armed = config.Name;
                _armedUntil = Environment.TickCount64 + ArmMilliseconds;
            }
            else
            {
                _armed = null;
                if (!Report(Delete(list, config.Name, _deleteRevision), $"Deleted config \"{config.Name}\"")) return;
                context.Changed();
            }
        }
    }
}
