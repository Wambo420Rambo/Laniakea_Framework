namespace Laniakea;

/// <summary>Where notifications show (<see cref="LaniakeaOptions.NotificationCorner"/>).</summary>
public enum ScreenCorner
{
    /// <summary>Top left of the screen, or of the game's picture with a target.</summary>
    TopLeft,

    /// <summary>Top right.</summary>
    TopRight,

    /// <summary>Bottom left.</summary>
    BottomLeft,

    /// <summary>Bottom right (the default).</summary>
    BottomRight,

    /// <summary>Wherever the user drags the box that shows while the menu is open. Starts bottom right.</summary>
    Custom,
}
