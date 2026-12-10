using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

// The two widgets the hand-drawn pages need, in Wayfinder's look.
public sealed partial class WayfinderLayout
{
    /// <summary>A row with a switch. True on the frame it is clicked; the caller changes the value.</summary>
    public bool Switch(Ui ui, string label, bool on)
    {
        var slot = ui.Row(label); // draws the label and returns the place on the right
        var area = new Rect(slot.Right - Neon.SwitchWidth, slot.Y, Neon.SwitchWidth, slot.H);
        var clicked = Clicked(area, label, out var hovered);
        Neon.Switch(ui.Painter, ui.Theme, area, Anim.Toward("wayfinder." + label, on ? 1f : 0f), hovered);
        return clicked;
    }

    /// <summary>A button in <paramref name="area"/>. Give buttons with the same text different ids.</summary>
    public bool Button(Ui ui, Rect area, string text, string? id = null, bool danger = false)
    {
        var clicked = Clicked(area, id ?? text, out var hovered);
        Neon.Button(ui.Painter, ui.Theme, area, text, danger ? ui.Theme.Danger : ui.Theme.Accent, main: !danger, hovered);
        return clicked;
    }
}
