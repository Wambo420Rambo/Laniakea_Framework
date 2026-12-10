using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Astra's button, for use inside a control.</summary>
public static class AstraButton
{
    /// <summary>True on the frame it is clicked.</summary>
    public static bool Draw(ControlContext context, Rect area, string text)
    {
        var clicked = context.Clicked(area, out var hovered, part: text);
        Neon.Button(context.Painter, context.Theme, area, text, context.Theme.Accent, main: false, hovered);
        return clicked;
    }
}
