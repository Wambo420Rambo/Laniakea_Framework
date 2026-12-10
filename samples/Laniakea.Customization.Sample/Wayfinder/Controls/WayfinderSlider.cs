using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>Wayfinder's slider for a whole number: <c>[WayfinderSlider(1, 5, Suffix = " m")] public int InteractionRange</c>.</summary>
public sealed class WayfinderSliderAttribute(int min, int max, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute(line, file)
{
    public int Step { get; set; } = 1;
    public string Suffix { get; set; } = "";

    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(int));
        return new WayfinderSliderControl(min, max, Step, Suffix);
    }
}

/// <summary>A glowing rail with the value beside it. Click or drag anywhere on it.</summary>
public sealed class WayfinderSliderControl(int min, int max, int step, string suffix) : Control<int>
{
    private const float ValueWidth = 70f;
    private const float Gap = 18f;

    // Makes the text once per value instead of once per frame.
    private readonly TextCache<int> _text = new(value => value + suffix);

    public override void Draw(ControlContext context, ref int value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var track = bounds with { W = bounds.W - ValueWidth - Gap };
        var dragging = context.Held(track, out var hovered);
        if (dragging)
        {
            var wanted = Math.Clamp((context.Mouse.X - track.X) / track.W, 0f, 1f) * (max - min);
            value = Math.Clamp(min + (int)MathF.Round(wanted / step) * step, min, max);
        }

        Neon.Rail(painter, theme, track, (float)(value - min) / (max - min), hovered || dragging);
        Neon.Value(painter, theme, new Rect(bounds.Right - ValueWidth, bounds.Y, ValueWidth, bounds.H), _text.Get(value));
    }

    // Values that come from a file or from code are kept in range too.
    public override void Sanitize(ref int value) => value = Math.Clamp(value, min, max);
}
