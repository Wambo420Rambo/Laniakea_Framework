using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Slider for a <c>float</c> or <c>int</c> between <paramref name="min"/> and
/// <paramref name="max"/>. On a <c>Vector2</c> it is a range slider with two
/// handles: <c>X</c> is the low end, <c>Y</c> the high end.
/// <code>[Slider(0, 300, Suffix = " m")] public Vector2 Distance = new(10, 120);</code>
/// </summary>
public sealed class SliderAttribute(float min, float max, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>The smallest value.</summary>
    public float Min { get; } = min;
    /// <summary>The largest value.</summary>
    public float Max { get; } = max;

    /// <summary>Value snaps to multiples of this. 0 = 1 for ints, free for floats.</summary>
    public float Step { get; set; }

    /// <summary>
    /// .NET number format for the value text, e.g. <c>"0°"</c> or <c>"0.00"</c>.
    /// Default: whole numbers for ints; as many decimals as <see cref="Step"/>
    /// has for floats (two if there is no step).
    /// </summary>
    public string? Format { get; set; }

    /// <summary>Text after the value, e.g. <c>" ms"</c>.</summary>
    public string? Suffix { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(float), typeof(int), typeof(System.Numerics.Vector2));
        if (!(Max > Min))
            throw new NotSupportedException($"Max ({Max}) must be greater than Min ({Min})");
        if (!float.IsFinite(Step) || Step < 0)
            throw new NotSupportedException($"Step must be a finite number of 0 or more ({Step})");
        if (valueType == typeof(int) && MathF.Ceiling(Min) > MathF.Floor(Max))
            throw new NotSupportedException($"has no whole number between Min ({Min}) and Max ({Max})");

        var range = new SliderRange(Min, Max, Step, Format, Suffix ?? "");
        if (valueType == typeof(System.Numerics.Vector2)) return new RangeSliderControl(range);
        return valueType == typeof(int) ? new IntSliderControl(range) : new FloatSliderControl(range);
    }
}
