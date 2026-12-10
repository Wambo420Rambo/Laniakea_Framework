using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>Wayfinder's switch: <c>[WayfinderToggle] public bool ShowCompass</c>. Labels, help texts and EnableIf work as for <c>[Toggle]</c>.</summary>
public sealed class WayfinderToggleAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<WayfinderToggleControl>(line, file);

/// <summary>Only the input: <see cref="Neon.Switch"/> has the look, and the hand-drawn pages use it too.</summary>
public sealed class WayfinderToggleControl : Control<bool>
{
    public override void Draw(ControlContext context, ref bool value)
    {
        var bounds = context.Bounds;
        var area = new Rect(bounds.Right - Neon.SwitchWidth, bounds.Y, Neon.SwitchWidth, bounds.H);
        if (context.Clicked(area, out var hovered)) value = !value;
        Neon.Switch(context.Painter, context.Theme, area, Anim.On(context, value), hovered);
    }
}
