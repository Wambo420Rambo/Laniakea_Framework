namespace Laniakea;

/// <summary>
/// Sizes of the on/off switch. Colours come from the theme's palette.
/// Change with <c>Themes.Dark with { Toggle = new() { Width = 36 } }</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods)] // theme files and the editor read them by name (kept when trimmed)
public sealed record ToggleStyle
{
    /// <summary>Width of the switch, in pixels.</summary>
    public float Width { get; init; } = 32f;
    /// <summary>Height of the switch, in pixels.</summary>
    public float Height { get; init; } = 18f;
    /// <summary>Radius of the knob, in pixels.</summary>
    public float KnobRadius { get; init; } = 7f;
    /// <summary>How far the glow of a switch that is on extends past the track.</summary>
    public float GlowSize { get; init; } = 3f;
}
