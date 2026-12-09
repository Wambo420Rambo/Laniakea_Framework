namespace Laniakea.Rendering;

/// <summary>Horizontal placement of text in its box.</summary>
public enum Align
{
    /// <summary>Against the left edge.</summary>
    Left,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>Against the right edge.</summary>
    Right,
}

/// <summary>The theme's three fonts.</summary>
public enum TextStyle
{
    /// <summary>Page titles and the app name (SemiBold, <see cref="Theme.TitleFontSize"/>).</summary>
    Title,
    /// <summary>Labels and values (Regular, <see cref="Theme.BodyFontSize"/>).</summary>
    Body,
    /// <summary>Headings, hints and badges (Medium, <see cref="Theme.CaptionFontSize"/>).</summary>
    Caption,
}

/// <summary>Which corners of a rectangle are rounded.</summary>
[Flags]
public enum Corners
{
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Top left.</summary>
    TopLeft = 1,
    /// <summary>Top right.</summary>
    TopRight = 2,
    /// <summary>Bottom left.</summary>
    BottomLeft = 4,
    /// <summary>Bottom right.</summary>
    BottomRight = 8,
    /// <summary>Top.</summary>
    Top = TopLeft | TopRight,
    /// <summary>Bottom.</summary>
    Bottom = BottomLeft | BottomRight,
    /// <summary>Left.</summary>
    Left = TopLeft | BottomLeft,
    /// <summary>Right.</summary>
    Right = TopRight | BottomRight,
    /// <summary>All.</summary>
    All = Top | Bottom,
}
