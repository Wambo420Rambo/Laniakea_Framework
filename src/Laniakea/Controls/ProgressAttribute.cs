using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A read-only bar for a <c>float</c> or <c>int</c> between
/// <paramref name="min"/> and <paramref name="max"/>, with the value beside it.
/// Your code sets the member; the user can't drag it. Not saved.
/// </summary>
public sealed class ProgressAttribute(float min, float max, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <summary>The value of an empty bar.</summary>
    public float Min { get; } = min;
    /// <summary>The value of a full bar.</summary>
    public float Max { get; } = max;

    /// <summary>.NET number format for the value, e.g. <c>"0%"</c> (0–1 shown as a percentage).</summary>
    public string? Format { get; set; }

    /// <summary>Text after the value, e.g. <c>" ms"</c>.</summary>
    public string? Suffix { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(float), typeof(int), typeof(double));
        if (!(Max > Min))
            throw new NotSupportedException($"Max ({Max}) must be greater than Min ({Min})");
        return new ProgressControl(new SliderRange(Min, Max, 0f, Format ?? (valueType == typeof(float) || valueType == typeof(double) ? "0.0" : "0"), Suffix ?? ""));
    }
}
