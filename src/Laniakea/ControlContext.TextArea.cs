using Laniakea.Rendering;

namespace Laniakea;

// A text box of several lines.
public readonly partial struct ControlContext
{
    /// <summary>
    /// A text box of several lines filling <paramref name="area"/>, in the
    /// theme's field style; Enter starts a new line. Returns true on the
    /// frames the text changed. <paramref name="maxLength"/> is the longest
    /// text that can be typed, in characters; a longer value is shown and kept whole.
    /// </summary>
    public bool TextArea(Rect area, ref string text, string placeholder = "", int maxLength = 1000, string part = "")
    {
        text ??= "";
        var theme = Theme;
        var painter = Painter;
        var id = App.Id(Join(part), ".area");
        var active = _interaction.ActiveText == id;
        painter.Fill(area, active ? Painter.WithAlpha(theme.Accent, 0.06f) : theme.Hover, theme.FrameRadius);
        painter.Border(area, active ? theme.AccentLine : theme.Line, theme.FrameRadius);
        if (text.Length == 0 && !active)
            painter.Text(TextStyle.Body, new Rect(area.X + 8f, area.Y + 4f, area.W - 16f, 22f), placeholder, theme.Ink3);

        var shown = area.Intersect(VisibleArea);
        if (!Enabled || _interaction.PopupOpen || shown.W < area.W - 0.5f || shown.H < area.H - 0.5f)
        {
            if (active) _interaction.ActiveText = null;
            if (text.Length > 0) painter.Literal(TextStyle.Body, new Rect(area.X + 8f, area.Y + 4f, area.W - 16f, 22f), text.Split('\n')[0], theme.Ink); // the user's text: never translated
            return false;
        }

        var before = text;
        TextInput.DrawMultiline(App.Id("##", id), area, ref text, maxLength, theme.Ink, theme.AccentTint, out var nowActive,
            editing: active || area.Contains(Mouse));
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
