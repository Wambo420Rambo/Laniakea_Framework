using System.Numerics;

namespace Laniakea.Theming;

/// <summary>
/// Builds the theme the menu draws with from the app's theme and the choices
/// on the Theme page: preset colours, accent, menu opacity (page area and
/// cards) and sidebar opacity. Text colours never fade.
/// </summary>
internal static class ThemeLook
{
    /// <summary>The accent each preset brings (the Default preset keeps the app's own).</summary>
    public static Vector4 AccentOf(ThemePreset preset, Theme app) => preset switch
    {
        ThemePreset.Midnight => Theme.Rgb(0x5B8CFF),
        ThemePreset.Graphite => Theme.Rgb(0x2EC4B6),
        ThemePreset.Obsidian => Theme.Rgb(0xFF4D5E),
        ThemePreset.Rose => Theme.Rgb(0xFF7AB6),
        _ => app.Accent,
    };

    /// <summary>A preset as a whole theme: its surfaces and its accent.</summary>
    public static Theme Preset(Theme app, ThemePreset preset) => WithAccent(WithPreset(app, preset), AccentOf(preset, app));

    /// <summary>A picked theme with the user's accent and opacity on top.</summary>
    /// <param name="picked">The theme picked on the Theme page.</param>
    /// <param name="accent">The user's accent colour.</param>
    /// <param name="opacity">Menu opacity: the page area's background and its cards.</param>
    /// <param name="sidebarOpacity">The sidebar's background.</param>
    public static Theme Compose(Theme picked, Vector4 accent, float opacity, float sidebarOpacity = 1f)
    {
        var theme = accent with { W = 1f } == picked.Accent with { W = 1f } ? picked : WithAccent(picked, accent with { W = 1f });
        return Faded(theme, opacity, sidebarOpacity);
    }

    public static Theme Compose(Theme app, ThemePreset preset, Vector4 accent, float opacity, float sidebarOpacity = 1f)
    {
        var theme = WithAccent(WithPreset(app, preset), accent with { W = 1f });
        return Faded(theme, opacity, sidebarOpacity);
    }

    private static Theme Faded(Theme theme, float opacity, float sidebarOpacity)
    {
        opacity = Math.Clamp(opacity, 0.2f, 1f);
        var sidebar = Math.Clamp(sidebarOpacity, 0.2f, 1f);
        return theme with
        {
            Base = Fade(theme.Base, opacity),
            Sidebar = Fade(theme.Sidebar, sidebar),
            SidebarTop = Fade(theme.SidebarTop, sidebar),
            SidebarBottom = Fade(theme.SidebarBottom, sidebar),
            Surface = Fade(theme.Surface, opacity), // cards fill most of the page area
        };
    }

    /// <summary>Every accent colour of the theme, worked out from one colour.</summary>
    public static Theme WithAccent(Theme theme, Vector4 accent)
    {
        var light = Vector4.Lerp(accent, Vector4.One, 0.42f) with { W = 1f };
        return theme with
        {
            Accent = accent,
            Accent2 = light,
            AccentTint = accent with { W = 0.14f },
            AccentTintStrong = accent with { W = 0.28f },
            AccentLine = accent with { W = 0.55f },
            AccentGlow = accent with { W = 0.10f },
            Accent2Line = light with { W = 0.28f },
        };
    }

    private static Theme WithPreset(Theme app, ThemePreset preset) => preset switch
    {
        ThemePreset.Midnight => Surfaces(app, 0x0A0E18, 0x0E1322, 0x0F1525, 0x0C111D, 0x121A2B, 0x18223A, 0x1F2B47, 0x141C30),
        ThemePreset.Graphite => Surfaces(app, 0x111213, 0x151617, 0x17181A, 0x131415, 0x1A1B1D, 0x222326, 0x2B2D31, 0x1C1D20),
        ThemePreset.Obsidian => Surfaces(app, 0x050506, 0x08080A, 0x0A0A0C, 0x060607, 0x0D0D10, 0x141418, 0x1B1B21, 0x101013),
        ThemePreset.Rose => Surfaces(app, 0x110C10, 0x161015, 0x181117, 0x130E12, 0x1B1319, 0x241A21, 0x2E212A, 0x1E151B),
        _ => app,
    };

    private static Theme Surfaces(Theme app, uint baseColour, uint sidebar, uint sidebarTop, uint sidebarBottom,
        uint surface, uint surface2, uint surface3, uint popup) => app with
    {
        Base = Theme.Rgb(baseColour),
        Sidebar = Theme.Rgb(sidebar),
        SidebarTop = Theme.Rgb(sidebarTop),
        SidebarBottom = Theme.Rgb(sidebarBottom),
        Surface = Theme.Rgb(surface),
        Surface2 = Theme.Rgb(surface2),
        Surface3 = Theme.Rgb(surface3),
        Popup = Theme.Rgb(popup),
    };

    private static Vector4 Fade(Vector4 colour, float opacity) => colour with { W = colour.W * opacity };
}
