using System.Numerics;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Layout;

/// <summary>
/// One section card: heading with icon, then one row per visible setting.
/// A row with options has a cog beside its label; open, its options show
/// indented under it. Clicking the heading folds the card to just the heading
/// (cards whose first row shares the heading line, like the Aim point card, don't fold).
/// </summary>
internal sealed class SectionCard(Skin skin, Interaction interaction)
{
    private Theme t => skin.Theme;

    private readonly RowView _row = new(interaction);
    private readonly List<Row> _rows = []; // reused every frame: drawing allocates nothing

    /// <summary>The rows the card shows right now, in order (hidden rows and closed options left out).</summary>
    public static IEnumerable<Row> Shown(Section section) =>
        section.Collapsed && CanFold(section) ? [] : AllShown(section);

    private static IEnumerable<Row> AllShown(Section section) =>
        section.Rows.SelectMany(row => row.WithOpenOptions()).Where(row => row.Visible);

    /// <summary>Card height for <paramref name="section"/>: header, rows, bottom padding (a folded card is just its heading).</summary>
    public float Height(Section section)
    {
        if (section.Collapsed && CanFold(section)) return t.CardPaddingX * 2f + t.RowHeight;
        var height = HeaderHeight(section) + t.CardPaddingBottom;
        foreach (var row in ShownRows(section)) height += row.Control.LayoutHeight(t, row.Label) + t.RowGap;
        return height;
    }

    internal float RowOffset(Section section, Row? target)
    {
        var top = HeaderHeight(section);
        foreach (var row in ShownRows(section))
        {
            if (row == target) return top;
            top += row.Control.LayoutHeight(t, row.Label) + t.RowGap;
        }
        return 0;
    }

    // The rows the card shows, in the reused list.
    private List<Row> ShownRows(Section section)
    {
        _rows.Clear();
        if (section.Collapsed && CanFold(section)) return _rows;
        AddShown(section, _rows);
        return _rows;
    }

    private static void AddShown(Section section, List<Row> into)
    {
        for (var i = 0; i < section.Rows.Count; i++) section.Rows[i].AddOpen(into);
        into.RemoveAll(static row => !row.Visible);
    }

    /// <summary>A card folds by its heading, unless it has none or its first row shares the heading line.</summary>
    public static bool CanFold(Section section) => HasHeading(section) && !WideFirst(section);

    /// <summary>
    /// Draws the card. Only the part inside <paramref name="visible"/> reacts
    /// to the mouse. <paramref name="highlight"/> is flashed (a search jump),
    /// at <paramref name="strength"/> 0–1.
    /// </summary>
    public void Draw(Painter p, Rect card, Section section, Rect visible, Row? highlight = null, float strength = 0f)
    {
        p.Fill(card, t.Surface, t.CardRadius);
        p.Border(card, t.Line, t.CardRadius);
        // Faint top highlight, inset by the corner radius.
        p.Divider(new Vector2(card.X + t.CardRadius, card.Y + 1f),
            new Vector2(card.Right - t.CardRadius, card.Y + 1f), t.CardHighlight);

        if (HasHeading(section))
            DrawHeading(p, card, section, visible);
        if (section.Collapsed && CanFold(section)) return;

        var y = card.Y + HeaderHeight(section);
        foreach (var row in ShownRows(section))
        {
            var height = row.Control.LayoutHeight(t, row.Label);
            var indent = row.Depth * RowView.OptionIndent;
            var rowArea = new Rect(card.X + t.CardPaddingX + indent, y, card.W - t.CardPaddingX * 2f - indent, height);
            if (row.Depth > 0)
                p.Divider(new Vector2(rowArea.X - RowView.OptionIndent * 0.5f, y - t.RowGap * 0.5f),
                    new Vector2(rowArea.X - RowView.OptionIndent * 0.5f, y + height + t.RowGap * 0.5f), t.AccentLine);
            if (ReferenceEquals(row, highlight))
                p.Fill(rowArea.Inset(-4f), Painter.WithAlpha(t.Accent, 0.18f * strength), t.FrameRadius);
            _row.Draw(p, rowArea, row, visible, t);
            y += height + t.RowGap;
        }
    }

    private static bool HasHeading(Section section) => section.Title.Length > 0 || section.Icon != Icon.None || section.IconName is not null;

    // A wide first row shares the heading line (reference Aim point card: compact heading, chip beside it).
    private static bool WideFirst(Section section)
    {
        for (var i = 0; i < section.Rows.Count; i++)
            if (FirstShown(section.Rows[i]) is { } row) return row.Control.LayoutWide(row.Label) && row.Control.LayoutFillsCard(row.Label);
        return false;
    }

    // The first visible row of this row and its open options.
    private static Row? FirstShown(Row row)
    {
        if (row.Visible) return row;
        if (!row.Expanded) return null;
        for (var i = 0; i < row.Options.Count; i++)
            if (FirstShown(row.Options[i]) is { } shown) return shown;
        return null;
    }

    // A card without a title or icon, or with a wide first row, starts its rows right at the top padding.
    private float HeaderHeight(Section section) =>
        HasHeading(section) && !WideFirst(section) ? t.CardHeaderHeight : t.CardPaddingX;

    // Heading: a row-high strip inset like the content (reference: icon at +14,+20; text at +36, centred on +27).
    // Above a wide row it is the compact strip of the reference Aim point card (text centred on +22.5).
    private void DrawHeading(Painter p, Rect card, Section section, Rect visible)
    {
        var height = WideFirst(section) ? t.CompactHeadingHeight : t.RowHeight;
        var strip = new Rect(card.X + t.CardPaddingX, card.Y + t.CardPaddingX, card.W - t.CardPaddingX * 2f, height);
        var hovered = false;
        if (CanFold(section))
        {
            if (!interaction.PopupOpen && Interact.Clicked(section.FoldId, strip, visible, out hovered))
                section.Collapsed = !section.Collapsed;
            if (hovered) Interact.HandCursor();
            var size = t.CardIconSize;
            p.Icon(section.Collapsed ? Icon.ChevronDown : Icon.ChevronUp,
                new Rect(strip.Right - size, strip.Center.Y - size * 0.5f, size, size), hovered ? t.Ink : t.Ink3);
        }

        var textX = strip.X;
        if (section.Icon != Icon.None || section.IconName is not null)
        {
            var size = t.CardIconSize;
            p.Icon(section.Icon, section.IconName, new Rect(strip.X, strip.Center.Y - size * 0.5f, size, size), t.Ink2);
            textX += size + t.ItemInset;
        }

        p.Literal(TextStyle.Caption, new Rect(textX, strip.Y, strip.Right - textX, strip.H),
            interaction.Context.Heading(section.Title, section.HeadingText), hovered ? t.Ink : t.Ink2);
    }
}
