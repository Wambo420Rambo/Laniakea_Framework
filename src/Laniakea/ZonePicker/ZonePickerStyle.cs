using System.Numerics;

namespace Laniakea;

/// <summary>Colours of the zone picker's body model.</summary>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods)] // theme files and the editor read them by name (kept when trimmed)
public sealed record ZonePickerStyle
{
    /// <summary>Background of the model frame.</summary>
    public Vector4 Frame { get; init; } = Theme.Rgb(0x111118);
    /// <summary>Fill of the body outline.</summary>
    public Vector4 BodyFill { get; init; } = Theme.Rgb(0x20202A);
    /// <summary>Fill of a zone.</summary>
    public Vector4 LimbFill { get; init; } = Theme.Rgb(0x23232D);
    /// <summary>Line of the body outline.</summary>
    public Vector4 BodyLine { get; init; } = Theme.Rgb(0xFFFFFF, 0.14f);
    /// <summary>Dashed centre line and measuring lines.</summary>
    public Vector4 Guide { get; init; } = Theme.Rgb(0xFFFFFF, 0.055f);
    /// <summary>Shadow under the feet.</summary>
    public Vector4 Ground { get; init; } = Theme.Rgb(0x000000, 0.42f);
    /// <summary>Fill of a hovered row plate.</summary>
    public Vector4 PlateHot { get; init; } = Theme.Rgb(0x332B4C);
    /// <summary>Fill of a selected row plate.</summary>
    public Vector4 PlateSelected { get; init; } = Theme.Rgb(0x352C63);
    /// <summary>Fill of a hovered zone.</summary>
    public Vector4 LimbHot { get; init; } = Theme.Rgb(0x342C52);
    /// <summary>Fill of a selected zone.</summary>
    public Vector4 LimbSelected { get; init; } = Theme.Rgb(0x3A3170);
}
