namespace Laniakea;

// The theme's sizes: window, sidebar, cards, rows, controls and fonts.
public sealed partial record Theme
{
    // ── Window ──────────────────────────────────────────────────────────
    /// <summary>Size in pixels: window width.</summary>
    public float WindowWidth { get; init; } = 800f;
    /// <summary>Size in pixels: window height.</summary>
    public float WindowHeight { get; init; } = 560f;
    /// <summary>Height of the strip along the top edge that drags the window.</summary>
    public float DragStripHeight { get; init; } = 50f;

    // ── Sidebar ─────────────────────────────────────────────────────────
    /// <summary>Size in pixels: sidebar width.</summary>
    public float SidebarWidth { get; init; } = 192f;
    /// <summary>Inset of sidebar content from the sidebar edges.</summary>
    public float SidebarPadding { get; init; } = 12f;
    /// <summary>Space above the app name and below the Exit app button.</summary>
    public float SidebarPaddingY { get; init; } = 14f;
    /// <summary>Size in pixels: brand height.</summary>
    public float BrandHeight { get; init; } = 26f;
    /// <summary>Inset of icons and text inside sidebar items and buttons, and the gap between them.</summary>
    public float ItemInset { get; init; } = 8f;
    /// <summary>Top of the search field, from the window top.</summary>
    public float SearchTop { get; init; } = 54f;
    /// <summary>Size in pixels: search height.</summary>
    public float SearchHeight { get; init; } = 28f;
    /// <summary>Height of the profile card at the bottom of the sidebar (shown when the settings have a <c>[Profile]</c>).</summary>
    public float ProfileCardHeight { get; init; } = 56f;
    /// <summary>Distance from the window top to the first sidebar group.</summary>
    public float NavTop { get; init; } = 100f;
    /// <summary>Size in pixels: nav item height.</summary>
    public float NavItemHeight { get; init; } = 32f;
    /// <summary>Size in pixels: nav item gap.</summary>
    public float NavItemGap { get; init; } = 4f;
    /// <summary>Size in pixels: nav icon size.</summary>
    public float NavIconSize { get; init; } = 18f;
    /// <summary>Size in pixels: group label height.</summary>
    public float GroupLabelHeight { get; init; } = 17f;
    /// <summary>Size in pixels: group label gap.</summary>
    public float GroupLabelGap { get; init; } = 6f;
    /// <summary>Extra space between two sidebar groups.</summary>
    public float GroupGap { get; init; } = 14f;

    // ── Top bar ─────────────────────────────────────────────────────────
    /// <summary>Size in pixels: top bar height.</summary>
    public float TopBarHeight { get; init; } = 56f;
    /// <summary>Size in pixels: close button size.</summary>
    public float CloseButtonSize { get; init; } = 24f;
    /// <summary>Distance from the window's right edge to the close button.</summary>
    public float CloseButtonMargin { get; init; } = 14f;
    /// <summary>Breadcrumb top, from the window top.</summary>
    public float BreadcrumbTop { get; init; } = 7f;
    /// <summary>Page title top, from the window top.</summary>
    public float PageTitleTop { get; init; } = 25f;

    // ── Workspace ───────────────────────────────────────────────────────
    /// <summary>Size in pixels: workspace padding x.</summary>
    public float WorkspacePaddingX { get; init; } = 18f;
    /// <summary>Size in pixels: workspace padding top.</summary>
    public float WorkspacePaddingTop { get; init; } = 14f;
    /// <summary>Size in pixels: workspace padding bottom.</summary>
    public float WorkspacePaddingBottom { get; init; } = 18f;
    /// <summary>Size in pixels: column gap.</summary>
    public float ColumnGap { get; init; } = 12f;
    /// <summary>Width of the left column (column 0). The right column fills the rest.</summary>
    public float LeftColumnWidth { get; init; } = 292f;
    /// <summary>Pixels scrolled per mouse-wheel notch, in the workspace and the sidebar.</summary>
    public float ScrollStep { get; init; } = 40f;
    /// <summary>Width of the thin bar shown when a page or the sidebar scrolls.</summary>
    public float ScrollBarWidth { get; init; } = 3f;

    // ── Section cards ───────────────────────────────────────────────────
    /// <summary>Vertical space between two cards in a column.</summary>
    public float SectionGap { get; init; } = 12f;
    /// <summary>Inset of card content from the card's left and right edges.</summary>
    public float CardPaddingX { get; init; } = 14f;
    /// <summary>Card top to the first row (heading lives in here).</summary>
    public float CardHeaderHeight { get; init; } = 52f;
    /// <summary>Space below the last row.</summary>
    public float CardPaddingBottom { get; init; } = 8f;
    /// <summary>Size in pixels: card icon size.</summary>
    public float CardIconSize { get; init; } = 14f;
    /// <summary>Heading height in a card whose first row is a wide control (the reference's Aim point card).</summary>
    public float CompactHeadingHeight { get; init; } = 17f;
    /// <summary>Size in pixels: row height.</summary>
    public float RowHeight { get; init; } = 26f;
    /// <summary>Space between two rows.</summary>
    public float RowGap { get; init; } = 8f;
    /// <summary>Width of the control on the right of a row; the label gets the rest.</summary>
    public float ControlWidth { get; init; } = 158f;

    // ── Controls ────────────────────────────────────────────────────────
    /// <summary>Look: toggle.</summary>
    public ToggleStyle Toggle { get; init; } = new();
    /// <summary>Look: slider.</summary>
    public SliderStyle Slider { get; init; } = new();
    /// <summary>Look: dropdown.</summary>
    public DropdownStyle Dropdown { get; init; } = new();
    /// <summary>Look: zone picker.</summary>
    public ZonePickerStyle ZonePicker { get; init; } = new();

    // ── Buttons ─────────────────────────────────────────────────────────
    /// <summary>Size in pixels: button height.</summary>
    public float ButtonHeight { get; init; } = 28f;
    /// <summary>Size in pixels: small icon size.</summary>
    public float SmallIconSize { get; init; } = 14f;
    /// <summary>Size in pixels: badge height.</summary>
    public float BadgeHeight { get; init; } = 18f;

    // ── Fonts ───────────────────────────────────────────────────────────
    /// <summary>Page titles and the app name (SemiBold).</summary>
    public float TitleFontSize { get; init; } = 19f;
    /// <summary>Labels and sidebar items (Regular).</summary>
    public float BodyFontSize { get; init; } = 15f;
    /// <summary>Headings, hints and badges (Medium).</summary>
    public float CaptionFontSize { get; init; } = 13f;

    // ── Panels, lists, motion ───────────────────────────────────────────
    /// <summary>Size in pixels: a panel's title bar (what it is dragged by).</summary>
    public float PanelTitleHeight { get; init; } = 26f;
    /// <summary>Size in pixels: space inside a panel's edges.</summary>
    public float PanelPadding { get; init; } = 10f;
    /// <summary>Size in pixels: how far an editable list's item editors are indented.</summary>
    public float ListIndent { get; init; } = 22f;
    /// <summary>How fast animations settle (<see cref="Rendering.Anim"/>): higher is snappier, 15 is about a fifth of a second.</summary>
    public float AnimationSpeed { get; init; } = 15f;
}
