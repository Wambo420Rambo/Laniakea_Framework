using System.Numerics;

namespace Laniakea;

/// <summary>
/// Every colour, radius, size and font size the menu uses. Swap the whole
/// theme, or change a few values: <c>Themes.Dark with { Accent = ... }</c>.
/// Sizes are in pixels. Sizes that belong to one control are grouped in a
/// style record of their own (<see cref="Toggle"/>); a custom control can
/// follow the same pattern and use the palette below for its colours.
/// </summary>
[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties | System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicMethods)] // theme files and the editor read them by name (kept when trimmed)
public sealed partial record Theme
{
    // ── Colours ─────────────────────────────────────────────────────────
    /// <summary>Colour: base.</summary>
    public Vector4 Base { get; init; } = Rgb(0x0C0C10);
    /// <summary>Colour: sidebar.</summary>
    public Vector4 Sidebar { get; init; } = Rgb(0x101015);
    /// <summary>Colour: sidebar top.</summary>
    public Vector4 SidebarTop { get; init; } = Rgb(0x111116);
    /// <summary>Colour: sidebar bottom.</summary>
    public Vector4 SidebarBottom { get; init; } = Rgb(0x0E0E13);
    /// <summary>Colour: surface.</summary>
    public Vector4 Surface { get; init; } = Rgb(0x141419);
    /// <summary>Colour: surface2.</summary>
    public Vector4 Surface2 { get; init; } = Rgb(0x1B1B23);
    /// <summary>Colour: surface3.</summary>
    public Vector4 Surface3 { get; init; } = Rgb(0x23232D);
    /// <summary>Colour: popup.</summary>
    public Vector4 Popup { get; init; } = Rgb(0x17171F);
    /// <summary>Dims the screen behind a dialog (<see cref="LaniakeaApp{TSettings}.Confirm"/>).</summary>
    public Vector4 Scrim { get; init; } = Rgb(0x000000, 0.45f);

    /// <summary>Primary text.</summary>
    public Vector4 Ink { get; init; } = Rgb(0xECECF2);
    /// <summary>Secondary text and idle icons.</summary>
    public Vector4 Ink2 { get; init; } = Rgb(0x9A9AA8);
    /// <summary>Muted text: headings, hints.</summary>
    public Vector4 Ink3 { get; init; } = Rgb(0x6C6C7A);

    /// <summary>Colour: accent.</summary>
    public Vector4 Accent { get; init; } = Rgb(0x7C6BFF);
    /// <summary>Colour: accent2.</summary>
    public Vector4 Accent2 { get; init; } = Rgb(0xB4A8FF);
    /// <summary>Colour: accent tint.</summary>
    public Vector4 AccentTint { get; init; } = new(0.486f, 0.420f, 1.000f, 0.14f);
    /// <summary>Colour: accent tint strong.</summary>
    public Vector4 AccentTintStrong { get; init; } = new(0.486f, 0.420f, 1.000f, 0.28f);
    /// <summary>Colour: accent line.</summary>
    public Vector4 AccentLine { get; init; } = new(0.486f, 0.420f, 1.000f, 0.55f);
    /// <summary>Soft glow around an active control (toggle that is on).</summary>
    public Vector4 AccentGlow { get; init; } = Rgb(0x7C6BFF, 0.10f);
    /// <summary>Border of an accent-filled control.</summary>
    public Vector4 Accent2Line { get; init; } = Rgb(0xB4A8FF, 0.28f);
    /// <summary>Colour: mint.</summary>
    public Vector4 Mint { get; init; } = Rgb(0x4FD6A4);
    /// <summary>Colour: danger.</summary>
    public Vector4 Danger { get; init; } = Rgb(0xFF5C6C);

    /// <summary>Colour: line.</summary>
    public Vector4 Line { get; init; } = Rgb(0xFFFFFF, 0.065f);
    /// <summary>Colour: line2.</summary>
    public Vector4 Line2 { get; init; } = Rgb(0xFFFFFF, 0.115f);
    /// <summary>Colour: hover.</summary>
    public Vector4 Hover { get; init; } = new(1f, 1f, 1f, 0.04f);
    /// <summary>Colour: hover strong.</summary>
    public Vector4 HoverStrong { get; init; } = new(1f, 1f, 1f, 0.065f);
    /// <summary>Colour: card highlight.</summary>
    public Vector4 CardHighlight { get; init; } = Rgb(0xFFFFFF, 0.024f);
    /// <summary>Empty part of a slider rail.</summary>
    public Vector4 Rail { get; init; } = new(1f, 1f, 1f, 0.08f);
    /// <summary>Colour: rail hover.</summary>
    public Vector4 RailHover { get; init; } = new(1f, 1f, 1f, 0.12f);
    /// <summary>Colour: frame highlight.</summary>
    public Vector4 FrameHighlight { get; init; } = Rgb(0xFFFFFF, 0.035f);

    // ── Radii ───────────────────────────────────────────────────────────
    /// <summary>Size in pixels: window radius.</summary>
    public float WindowRadius { get; init; } = 8f;
    /// <summary>Size in pixels: card radius.</summary>
    public float CardRadius { get; init; } = 6f;
    /// <summary>Size in pixels: frame radius.</summary>
    public float FrameRadius { get; init; } = 5f;
    /// <summary>Size in pixels: badge radius.</summary>
    public float BadgeRadius { get; init; } = 3f;

    /// <summary>Colour from a hex RGB value, e.g. <c>Theme.Rgb(0x7C6BFF)</c>.</summary>
    public static Vector4 Rgb(uint rgb, float alpha = 1f) => new(
        ((rgb >> 16) & 0xFF) / 255f,
        ((rgb >> 8) & 0xFF) / 255f,
        (rgb & 0xFF) / 255f,
        alpha);

    /// <summary>
    /// This theme with <paramref name="accent"/> as its accent colour, and the
    /// tints made from it (hover glow, lines, the lighter second accent) so
    /// nothing of the old accent is left: <c>Themes.Dark.WithAccent(new(1f, 0.25f, 0.3f, 1f))</c>.
    /// </summary>
    public Theme WithAccent(Vector4 accent) => Theming.ThemeLook.WithAccent(this, accent with { W = 1f });
}

/// <summary>Ready-made themes.</summary>
public static class Themes
{
    /// <summary>The Laniakea UI look.</summary>
    public static Theme Dark { get; } = new();
}
