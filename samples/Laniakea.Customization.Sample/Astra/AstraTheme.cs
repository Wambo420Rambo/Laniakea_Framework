using System.Numerics;
using static Laniakea.Theme;

namespace Laniakea.Customization.Astra;

/// <summary>Astra's palette and sizes: violet night, dark glass and one neon accent, adjusted by the Appearance page.</summary>
public static class AstraTheme
{
    private const float InstantAnimation = 10_000f;

    private static readonly Theme Base = Themes.Dark with
    {
        // Base is see-through: the layout paints the picture behind everything.
        Base = Rgb(0x0B0520, 0f), Sidebar = Rgb(0x0F0628), SidebarTop = Rgb(0x0B0420), SidebarBottom = Rgb(0x08031A),
        Surface = Rgb(0x120A2C, 0.91f), Surface2 = Rgb(0x1A1038), Surface3 = Rgb(0x2C1B5C), Popup = Rgb(0x160C34),
        Ink = Rgb(0xF6F0FF), Ink2 = Rgb(0xBFB0E2), Ink3 = Rgb(0x8E7FB8),
        Line2 = Rgb(0xA98BFF, 0.28f), Rail = Rgb(0xA98BFF, 0.22f), Hover = Rgb(0xA98BFF, 0.10f), HoverStrong = Rgb(0xA98BFF, 0.16f),

        WindowRadius = 16, CardRadius = 12, FrameRadius = 8,
        WindowWidth = 1240, WindowHeight = 720, SidebarWidth = 220, SidebarPadding = 18,
        WorkspacePaddingX = 0, WorkspacePaddingTop = 14, WorkspacePaddingBottom = 12,
        LeftColumnWidth = 410, ColumnGap = 14, SectionGap = 12, CardPaddingX = 18, CardHeaderHeight = 58, CardPaddingBottom = 16,
        RowHeight = 38, RowGap = 10, ControlWidth = 196,
        TitleFontSize = 34, BodyFontSize = 16, CaptionFontSize = 13,
    };

    /// <summary>The colour behind everything, opaque.</summary>
    public static Vector4 Night(Theme theme) => theme.Base with { W = 1f };

    /// <summary>The theme for the Appearance page's current values. Everything that draws reads it, so one new theme changes the whole menu.</summary>
    public static Theme For(Appearance look)
    {
        var opacity = look.SidebarOpacity / 100f;
        var theme = Base.WithAccent(look.Accent with { W = 1f });
        return theme with
        {
            Line = theme.Accent with { W = 0.38f },
            CardHighlight = theme.Accent2 with { W = 0.55f },
            Sidebar = Base.Sidebar with { W = opacity },
            SidebarTop = Base.SidebarTop with { W = opacity },
            SidebarBottom = Base.SidebarBottom with { W = opacity },
            NavItemHeight = look.CompactNavigation ? 36f : 48f,
            NavItemGap = look.CompactNavigation ? 4f : 10f,
            AnimationSpeed = look.MotionEffects ? Base.AnimationSpeed : InstantAnimation,
        };
    }
}
