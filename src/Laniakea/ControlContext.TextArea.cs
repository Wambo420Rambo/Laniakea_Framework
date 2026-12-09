using Laniakea.Rendering;

namespace Laniakea;

// A text box of several lines.
public readonly partial struct ControlContext
{
    /// <summary>
    /// A text box of several lines filling <paramref name="area"/>, in the
    /// theme's field style; Enter starts a new line. Returns true on the
    /// frames the text changed. <paramref name="maxLength"/> is the longest
    /// text in characters.
    /// </summary>
    public bool TextArea(Rect area, ref string text, string placeholder = "", int maxLength = 1000, string part = "")
    {
        text ??= "";
        var theme = Theme;
        var painter = Painter;
        var id = Host.LaniakeaContext.Current.Id(Join(part), ".area");
        var active = _interaction.ActiveText == id;
        painter.Fill(area, active ? Painter.WithAlpha(theme.Accent, 0.06f) : theme.Hover, theme.FrameRadius);
        painter.Border(area, active ? theme.AccentLine : theme.Line, theme.FrameRadius);
        if (text.Length == 0 && !active)
            painter.Text(TextStyle.Body, new Rect(area.X + 8f, area.Y + 4f, area.W - 16f, 22f), placeholder, theme.Ink3);

        var shown = area.Intersect(VisibleArea);
        if (!Enabled || _interaction.PopupOpen || shown.H < area.H - 0.5f)
        {
            if (active) _interaction.ActiveText = null;
            if (text.Length > 0) painter.Text(TextStyle.Body, new Rect(area.X + 8f, area.Y + 4f, area.W - 16f, 22f), text.Split('\n')[0], theme.Ink);
            return false;
        }

        var before = text;
        TextInput.DrawMultiline(Host.LaniakeaContext.Current.Id("##", id), area, ref text, (uint)Math.Max(1, maxLength) + 1, theme.Ink, theme.AccentTint, out var nowActive);
        if (nowActive)
        {
            _interaction.ActiveText = id;
            _interaction.Typing = true;
        }
        else if (active)
        {
            _interaction.ActiveText = null;
        }

        return text != before;
    }
}
