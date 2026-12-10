using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Astra's slider for a whole number: <c>[AstraSlider(50, 100, Suffix = "%")] public int SidebarOpacity</c>.</summary>
public sealed class AstraSliderAttribute(int min, int max, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute(line, file)
{
    public string Suffix { get; set; } = "";

    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(int));
        return new AstraSliderControl(min, max, Suffix);
    }
}

/// <summary>A glowing rail with the value beside it. Click or drag anywhere on it.</summary>
public sealed class AstraSliderControl(int min, int max, string suffix) : Control<int>
{
    private const float ValueWidth = 56f;
    private const float Gap = 18f;

    // Makes the text once per value instead of once per frame.
    private readonly TextCache<int> _text = new(value => value + suffix);

    public override void Draw(ControlContext context, ref int value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var track = bounds with { W = bounds.W - ValueWidth - Gap };

        // Held stays true while the button is down, also outside the track.
        var dragging = context.Held(track, out var hovered);
        if (dragging)
            value = min + (int)MathF.Round(Math.Clamp((context.Mouse.X - track.X) / track.W, 0f, 1f) * (max - min));

        Neon.Rail(painter, theme, track, (float)(value - min) / (max - min), hovered || dragging);
        Neon.Value(painter, theme, new Rect(bounds.Right - ValueWidth, bounds.Y, ValueWidth, bounds.H), _text.Get(value));
    }

    // Values that come from a file or from code are kept in range too.
    public override void Sanitize(ref int value) => value = Math.Clamp(value, min, max);
}
