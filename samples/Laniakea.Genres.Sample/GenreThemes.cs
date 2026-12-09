using Laniakea;
using static Laniakea.Theme;

namespace Laniakea.Genres;

/// <summary>
/// One theme per example menu. A theme is a record: start from Themes.Dark, change
/// the surfaces and text colours with "with", then let WithAccent work out the accent
/// tints (hover glow, lines, tints) from one colour. Sizes and radii are in the same record.
/// All four are also offered on every menu's Theme page (LaniakeaOptions.ExtraThemes).
/// </summary>
public static class GenreThemes
{
    /// <summary>Tactical shooter: cold steel blue and an icy cyan accent, sharp corners.</summary>
    public static Theme Arctic { get; } = (Themes.Dark with
    {
        Base = Rgb(0x070B10), Sidebar = Rgb(0x0A1017), SidebarTop = Rgb(0x0B121A), SidebarBottom = Rgb(0x080D13),
        Surface = Rgb(0x0E151E), Surface2 = Rgb(0x142030), Surface3 = Rgb(0x1B2A3D), Popup = Rgb(0x111A26),
        Ink = Rgb(0xE6F1FA), Ink2 = Rgb(0x8FA6BA), Ink3 = Rgb(0x5D7387),
        Mint = Rgb(0x52E3B0), Danger = Rgb(0xFF4D5E),
        WindowRadius = 3, CardRadius = 2, FrameRadius = 2, BadgeRadius = 1,
        WindowWidth = 980, WindowHeight = 720, LeftColumnWidth = 370,
        ControlWidth = 200, // room for values like "5 – 120 ms" beside the slider
    }).WithAccent(Rgb(0x38C6F4));

    /// <summary>Survival: moss green surfaces, warm bone text and an amber accent.</summary>
    public static Theme Overgrowth { get; } = (Themes.Dark with
    {
        Base = Rgb(0x0B0D09), Sidebar = Rgb(0x10130D), SidebarTop = Rgb(0x12160F), SidebarBottom = Rgb(0x0D100B),
        Surface = Rgb(0x151A11), Surface2 = Rgb(0x1D2418), Surface3 = Rgb(0x262F1F), Popup = Rgb(0x181E14),
        Ink = Rgb(0xEFE9DA), Ink2 = Rgb(0xAFA68F), Ink3 = Rgb(0x7A7462),
        Mint = Rgb(0x8BD46A), Danger = Rgb(0xE85A3C),
        WindowRadius = 6, CardRadius = 5, FrameRadius = 4,
        WindowWidth = 980, WindowHeight = 720, LeftColumnWidth = 370,
        ControlWidth = 200, // room for values like "5 – 120 ms" beside the slider
    }).WithAccent(Rgb(0xF2A93B));

    /// <summary>
    /// Anime RPG, "Sakura Dusk": deep plum night, sakura pink accent, lavender second
    /// accent, soft round corners and a bigger, bouncier toggle. Pure colours, no pictures.
    /// </summary>
    public static Theme SakuraDusk { get; } = (Themes.Dark with
    {
        Base = Rgb(0x150D1B), Sidebar = Rgb(0x1B1022), SidebarTop = Rgb(0x221429), SidebarBottom = Rgb(0x170E1D),
        Surface = Rgb(0x221529), Surface2 = Rgb(0x2C1C36), Surface3 = Rgb(0x382344), Popup = Rgb(0x26172E),
        Ink = Rgb(0xFFF0F8), Ink2 = Rgb(0xD9AFCB), Ink3 = Rgb(0x9C7594),
        Mint = Rgb(0x7DF0D2), Danger = Rgb(0xFF5C8A),
        Line = Rgb(0xFFB7DD, 0.08f), Line2 = Rgb(0xFFB7DD, 0.15f),
        WindowRadius = 16, CardRadius = 12, FrameRadius = 10, BadgeRadius = 8,
        Toggle = new ToggleStyle { Width = 36, Height = 20, KnobRadius = 8, GlowSize = 5 },
        WindowWidth = 980, WindowHeight = 720, LeftColumnWidth = 370,
        ControlWidth = 200, // room for values like "5 – 120 ms" beside the slider
    }).WithAccent(Rgb(0xFF8FC7)) with
    {
        // WithAccent makes Accent2 a lighter pink; lavender looks more "magical girl".
        Accent2 = Rgb(0xC9A7FF),
        Accent2Line = Rgb(0xC9A7FF, 0.30f),
    };

    /// <summary>Racing, "Neon Drift": synthwave night, hot magenta accent, wide controls.</summary>
    public static Theme NeonDrift { get; } = (Themes.Dark with
    {
        Base = Rgb(0x08061A), Sidebar = Rgb(0x0C0922), SidebarTop = Rgb(0x120C2E), SidebarBottom = Rgb(0x0A071C),
        Surface = Rgb(0x110D2A), Surface2 = Rgb(0x191338), Surface3 = Rgb(0x231B48), Popup = Rgb(0x150F31),
        Ink = Rgb(0xF2EEFF), Ink2 = Rgb(0xA79BD6), Ink3 = Rgb(0x6F64A0),
        Mint = Rgb(0x2EF2E0), Danger = Rgb(0xFF3D6E),
        WindowRadius = 10, CardRadius = 8, FrameRadius = 6,
        Slider = new SliderStyle { TrackWidth = 120, RailHeight = 5, ThumbRadius = 6, ThumbHoverRadius = 7, ThumbGlowRadius = 12 },
        WindowWidth = 1000, WindowHeight = 720, LeftColumnWidth = 380,
        ControlWidth = 210, // the value ("8250 rpm") gets what the track leaves
    }).WithAccent(Rgb(0xFF2EC4)) with
    {
        Accent2 = Rgb(0x2EF2E0), // cyan as the second neon colour
        Accent2Line = Rgb(0x2EF2E0, 0.30f),
    };

    /// <summary>All four by name, for the Theme page of every example menu.</summary>
    public static IReadOnlyDictionary<string, Theme> All { get; } = new Dictionary<string, Theme>
    {
        ["Arctic Ops"] = Arctic,
        ["Overgrowth"] = Overgrowth,
        ["Sakura Dusk"] = SakuraDusk,
        ["Neon Drift"] = NeonDrift,
    };
}
