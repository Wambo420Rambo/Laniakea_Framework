namespace Laniakea.Rendering;

/// <summary>
/// How the menu looks right now. Every part of the shell reads it each frame,
/// so the built-in Theme page can change colours, the background picture and
/// the size while the menu runs.
/// </summary>
internal sealed class Skin(Theme theme)
{
    public Theme Theme { get; set; } = theme;

    /// <summary>Full path of the window's background picture, or null.</summary>
    public string? Background { get; set; }

    /// <summary>How strongly the background picture shows, 0–1.</summary>
    public float BackgroundStrength { get; set; } = 0.5f;

    /// <summary>True: the picture also shows behind the sidebar. False: only behind the pages.</summary>
    public bool BackgroundUnderSidebar { get; set; } = true;

    /// <summary>UI scale on top of the screen's own size, 1 = 100 %.</summary>
    public float Scale { get; set; } = 1f;
}
