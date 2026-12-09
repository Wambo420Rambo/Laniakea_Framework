namespace Laniakea;

/// <summary>Sizes of the slider: a rail on the left, the value text on the right.</summary>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods)] // theme files and the editor read them by name (kept when trimmed)
public sealed record SliderStyle
{
    /// <summary>Width of the draggable track (the rest of the slot shows the value).</summary>
    public float TrackWidth { get; init; } = 112f;
    /// <summary>Height of the rail, in pixels.</summary>
    public float RailHeight { get; init; } = 4f;
    /// <summary>Thumb radius, in pixels.</summary>
    public float ThumbRadius { get; init; } = 5f;
    /// <summary>Thumb radius while hovered or dragged, in pixels.</summary>
    public float ThumbHoverRadius { get; init; } = 6f;
    /// <summary>Soft circle around the thumb while hovered or dragged.</summary>
    public float ThumbGlowRadius { get; init; } = 9f;
}
