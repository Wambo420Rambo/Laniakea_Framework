namespace Laniakea;

/// <summary>Sizes of the dropdown field and its list.</summary>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods)] // theme files and the editor read them by name (kept when trimmed)
public sealed record DropdownStyle
{
    /// <summary>Size of the open/close arrow, in pixels.</summary>
    public float ChevronSize { get; init; } = 10f;
    /// <summary>Height of one option in the open list.</summary>
    public float OptionHeight { get; init; } = 26f;
    /// <summary>Inset of the options inside the list.</summary>
    public float ListPadding { get; init; } = 4f;
    /// <summary>Space between the field and the list below it.</summary>
    public float ListGap { get; init; } = 4f;
    /// <summary>Corner radius of an option in the open list, in pixels.</summary>
    public float OptionRadius { get; init; } = 3f;
}
