using Laniakea.Rendering;

namespace Laniakea;

/// <summary>The one flat button look, in a <see cref="ButtonStyle"/>.</summary>
public static class ButtonView
{
    /// <summary>Draws the button and returns true on the frame it is clicked.</summary>
    public static bool Draw(ControlContext context, Rect area, string text, string part, ButtonStyle style)
        => Draw(context, area, text, part, style, onRelease: style == ButtonStyle.Danger);

    internal static bool Draw(ControlContext context, Rect area, string text, string part, ButtonStyle style, bool onRelease)
    {
        var theme = context.Theme;
        var clicked = onRelease
            ? context.Released(area, out var hovered, part)
            : context.Clicked(area, out hovered, part);
        if (hovered) Interact.HandCursor();
        var (fill, line, ink) = style switch
        {
            ButtonStyle.Accent or ButtonStyle.Auto => (hovered ? theme.AccentTintStrong : theme.AccentTint, theme.AccentLine, theme.Ink),
            ButtonStyle.Danger => (Painter.WithAlpha(theme.Danger, hovered ? 0.24f : 0.16f), Painter.WithAlpha(theme.Danger, 0.6f), theme.Danger),
            ButtonStyle.Success => (Painter.WithAlpha(theme.Mint, hovered ? 0.24f : 0.16f), Painter.WithAlpha(theme.Mint, 0.6f), theme.Mint),
            _ => (hovered ? theme.HoverStrong : theme.Hover, hovered ? theme.Line2 : theme.Line, hovered ? theme.Ink : theme.Ink2),
        };
        context.Painter.Fill(area, fill, theme.FrameRadius);
        context.Painter.Border(area, line, theme.FrameRadius);
        context.Painter.Text(TextStyle.Caption, area, text, ink, Align.Center);
        return clicked;
    }
}
