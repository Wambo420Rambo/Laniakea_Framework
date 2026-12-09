namespace Laniakea.Panels;

/// <summary>What is saved for each panel: where the user put it and whether it is locked or hidden.</summary>
/// <param name="X">Left edge, in overlay pixels.</param>
/// <param name="Y">Top edge.</param>
/// <param name="W">Width.</param>
/// <param name="H">Height.</param>
/// <param name="Locked">Can't be dragged or resized.</param>
/// <param name="Visible">Shown at all.</param>
/// <param name="Moved">The user has dragged it (built-in panels then stop following their corner setting).</param>
internal readonly record struct PanelState(float X, float Y, float W, float H, bool Locked = false, bool Visible = true, bool Moved = false);
