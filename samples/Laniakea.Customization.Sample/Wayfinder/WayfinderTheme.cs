using System.Numerics;
using static Laniakea.Theme;

namespace Laniakea.Customization.Wayfinder;

/// <summary>Wayfinder's look, moonlight and ice blue glass, and what High contrast and Reduce motion do to it.</summary>
public static class WayfinderTheme
{
    private const float InstantAnimation = 10_000f;

    private static readonly Theme Normal = (Themes.Dark with
    {
        Base = Rgb(0x040B1A), Surface = Rgb(0x08162E, 0.88f), Surface2 = Rgb(0x0C1E3C), Surface3 = Rgb(0x17345F), Popup = Rgb(0x0A1A36),
        Sidebar = Rgb(0x040C1E, 0.50f), SidebarTop = Rgb(0x040C1E, 0.62f), SidebarBottom = Rgb(0x030916, 0.30f),
        Ink = Rgb(0xF0F9FF), Ink2 = Rgb(0xB0CAE6), Ink3 = Rgb(0x7F9CC2), Mint = Rgb(0x5FE0B0), Danger = Rgb(0xFF6F7D),
        Line = Rgb(0x4FC8FF, 0.34f), Line2 = Rgb(0x7FC8FF, 0.28f), CardHighlight = Rgb(0xA8EAFF, 0.55f),
        Rail = Rgb(0x7FC8FF, 0.20f), Hover = Rgb(0x7FC8FF, 0.09f), HoverStrong = Rgb(0x7FC8FF, 0.15f),

        WindowRadius = 16, CardRadius = 12, FrameRadius = 8, BadgeRadius = 5,
        WindowWidth = 1280, WindowHeight = 740, SidebarWidth = 236, SidebarPadding = 16, NavItemHeight = 42, NavItemGap = 6, TopBarHeight = 56,
        WorkspacePaddingX = 12, WorkspacePaddingTop = 12, WorkspacePaddingBottom = 6,
        LeftColumnWidth = 490, ColumnGap = 14, SectionGap = 12,
        CardPaddingX = 18, CardHeaderHeight = 54, CardPaddingBottom = 12, RowHeight = 40, RowGap = 10, ControlWidth = 240,
        TitleFontSize = 30, BodyFontSize = 15, CaptionFontSize = 13,
    }).WithAccent(Rgb(0x2FC4F8));

    private static readonly Theme Contrast = Normal with
    {
        Base = Rgb(0x000000), Surface = Rgb(0x000000), Surface2 = Rgb(0x000000), Surface3 = Rgb(0x1E1E1E), Popup = Rgb(0x000000),
        Sidebar = Rgb(0x000000), SidebarTop = Rgb(0x000000), SidebarBottom = Rgb(0x000000),
        Ink = Rgb(0xFFFFFF), Ink2 = Rgb(0xF0F0F0), Ink3 = Rgb(0xD0D0D0),
        Line = Rgb(0xFFFFFF, 0.6f), Line2 = Rgb(0xFFFFFF, 0.6f), Rail = Rgb(0xFFFFFF, 0.35f), CardHighlight = Rgb(0xFFFFFF, 0.8f),
    };

    public static Theme For(WayfinderSettings settings)
    {
        var theme = settings.HighContrast ? Contrast : Normal;
        return settings.ReduceMotion ? theme with { AnimationSpeed = InstantAnimation } : theme;
    }
}
