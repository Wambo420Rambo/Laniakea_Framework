using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Astra's switch: <c>[AstraToggle] public bool MotionEffects</c>. The label, its help text and right-click reset stay Laniakea UI's.</summary>
public sealed class AstraToggleAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<AstraToggleControl>(line, file);

/// <summary>Only the input: <see cref="Neon.Switch"/> has the look.</summary>
public sealed class AstraToggleControl : Control<bool>
{
    public override void Draw(ControlContext context, ref bool value)
    {
        var bounds = context.Bounds;
        var hit = new Rect(bounds.Right - Neon.SwitchWidth, bounds.Y, Neon.SwitchWidth, bounds.H);
        if (context.Clicked(hit, out var hovered)) value = !value;

        // Anim remembers a value per control between frames: the knob travels instead of jumping.
        Neon.Switch(context.Painter, context.Theme, hit, Anim.On(context, value), hovered);
    }
}
