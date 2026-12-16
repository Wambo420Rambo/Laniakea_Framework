using System.Runtime.CompilerServices;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Layout;

/// <summary>
/// The workspace under the top bar. Cards stack top to bottom in their
/// column; column 0 is on the left, column 1 fills the rest on the right.
/// The footer (save status, Reset) sits under column 0. A page taller than
/// the workspace scrolls with the mouse wheel.
/// </summary>
internal sealed class PageView(Skin skin, Interaction interaction, SettingsFile file)
{
    private Theme t => skin.Theme;

    private const long HighlightMilliseconds = 1600;

    private readonly SectionCard _card = new(skin, interaction);
    private readonly Footer _footer = new(skin, interaction, file);
    private readonly Dictionary<(Page, string?), ScrollArea> _scroll = [];
    private readonly List<Section> _cards = []; // reused every frame

    private Section? _revealSection;
    private Row? _highlightRow;
    private float _revealOffset;
    private long _highlightUntil;

    /// <summary>Scrolls <paramref name="section"/> into view on the next frame and flashes <paramref name="row"/>.</summary>
    public void Reveal(Section section, Row? row, Row? list = null)
    {
        _revealSection = section;
        _highlightRow = row;
        _revealOffset = _card.RowOffset(section, list ?? row);
        if (row is not null && list?.Control is Lists.IListItemSource source)
            _revealOffset += source.Reveal(row, t);
        _highlightUntil = Environment.TickCount64 + HighlightMilliseconds;
    }

    /// <summary>Draws the page in <paramref name="workspace"/>, inside the theme's padding.</summary>
    public void Draw(Painter p, Rect workspace, Page page, string? tab)
    {
        // Widths and heights are clamped to zero so a hand-made theme can't produce a negative rectangle (ImGui asserts).
        var area = new Rect(
            workspace.X + t.WorkspacePaddingX,
            workspace.Y + t.WorkspacePaddingTop,
            MathF.Max(0f, workspace.W - t.WorkspacePaddingX * 2f),
            MathF.Max(0f, workspace.H - t.WorkspacePaddingTop - t.WorkspacePaddingBottom));

        if (page.Custom is { } custom)
        {
            DrawCustom(p, area, page, custom);
            return;
        }

        // Give single-column pages all the available width.
        var leftWidth = MathF.Min(area.W, t.LeftColumnWidth);
        if (!HasRightColumn(page, tab)) leftWidth = area.W;
        var left = new Rect(area.X, area.Y, leftWidth, MathF.Max(0f, area.H - Footer.Height - t.SectionGap));
        var rightX = left.Right + t.ColumnGap;
        var right = new Rect(rightX, area.Y, MathF.Max(0f, area.Right - rightX), area.H);

        // One scroll position per page and tab, shared by both columns.
        if (!_scroll.TryGetValue((page, tab), out var scroll))
            _scroll[(page, tab)] = scroll = new ScrollArea(skin);
        var cards = _cards;
        cards.Clear();
        for (var i = 0; i < page.Sections.Count; i++)
            if (page.Sections[i] is var section && page.IsOn(section, tab) && section.Visible) cards.Add(section);
        var overflow = MathF.Max(ColumnHeight(cards, 0) - left.H, ColumnHeight(cards, 1) - right.H);
        var contentHeight = area.H + MathF.Max(0f, overflow);
        if (_revealSection is { } target && cards.Contains(target))
        {
            var viewport = target.Column == 0 ? left : right;
            scroll.ScrollTo(CardTop(cards, target) + Math.Max(0, _revealOffset - viewport.H * 0.4f));
        }
        _revealSection = null;
        scroll.Update(area, contentHeight, enabled: !interaction.PopupOpen, pageKeys: !interaction.Typing && !interaction.Capturing);

        var highlight = HighlightStrength();
        DrawColumn(p, left with { Y = left.Y - scroll.Offset }, left, cards, 0, highlight);
        DrawColumn(p, right with { Y = right.Y - scroll.Offset }, right, cards, 1, highlight);
        scroll.DrawBar(p, area, contentHeight, t.WorkspacePaddingX);

        _footer.Draw(p, new Rect(left.X, area.Bottom - Footer.Height, left.W, Footer.Height));
    }

    internal static bool HasRightColumn(Page page, string? tab)
    {
        for (var i = 0; i < page.Sections.Count; i++)
            if (page.Sections[i] is { Column: 1 } section && page.IsOn(section, tab) && section.Visible) return true;
        return false;
    }

    private sealed class CodePage(Ui ui, ScrollArea scroll)
    {
        public Ui Ui { get; } = ui;
        public ScrollArea Scroll { get; } = scroll;
        public float Height;
    }

    // Removing a custom page also releases its drawing callback and view state.
    private readonly ConditionalWeakTable<Page, CodePage> _codePages = new();

    // A page made from code: its widgets fill the whole workspace, which scrolls when they need more.
    private void DrawCustom(Painter p, Rect area, Page page, Action<Ui> draw)
    {
        if (!_codePages.TryGetValue(page, out var state))
        {
            state = new CodePage(new Ui(skin, interaction, page.Name), new ScrollArea(skin));
            _codePages.Add(page, state);
        }
        var scroll = state.Scroll;
        scroll.Update(area, MathF.Max(area.H, state.Height), enabled: !interaction.PopupOpen, pageKeys: !interaction.Typing && !interaction.Capturing);

        var content = new Rect(area.X, area.Y - scroll.Offset, area.W - 8f, area.H);
        p.PushClip(area);
        state.Ui.Begin(p, content, area);
        Host.Faults.Body(p, draw, state.Ui, "Page", page.Name);
        state.Height = state.Ui.End(content);
        p.PopClip();
        scroll.DrawBar(p, area, MathF.Max(area.H, state.Height), t.WorkspacePaddingX);
    }

    // 1 right after a jump, fading to 0.
    private float HighlightStrength()
    {
        var left = _highlightUntil - Environment.TickCount64;
        return left <= 0 ? 0f : MathF.Min(1f, left / (HighlightMilliseconds * 0.5f));
    }

    private float ColumnHeight(List<Section> cards, int column)
    {
        var height = 0f;
        var count = 0;
        foreach (var section in cards)
        {
            if (section.Column != column) continue;
            height += _card.Height(section);
            count++;
        }

        return height + MathF.Max(0, count - 1) * t.SectionGap;
    }

    // Distance from the column top to the card, with nothing scrolled.
    private float CardTop(List<Section> cards, Section target) => cards
        .Where(s => s.Column == target.Column)
        .TakeWhile(s => !ReferenceEquals(s, target))
        .Sum(s => _card.Height(s) + t.SectionGap);

    private void DrawColumn(Painter p, Rect columnArea, Rect visible, List<Section> cards, int column, float highlight)
    {
        p.PushClip(visible);
        var y = columnArea.Y;
        foreach (var section in cards)
        {
            if (section.Column != column) continue;
            var card = new Rect(columnArea.X, y, columnArea.W, _card.Height(section));
            if (card.Bottom >= visible.Y && card.Y <= visible.Bottom)
                _card.Draw(p, card, section, visible, highlight > 0f ? _highlightRow : null, highlight);
            y = card.Bottom + t.SectionGap;
        }
        p.PopClip();
    }
}
