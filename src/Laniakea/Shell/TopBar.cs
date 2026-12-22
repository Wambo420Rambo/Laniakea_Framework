using System.Numerics;
using ImGuiNET;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>Strip above the workspace: breadcrumb, page title, the page's tabs and the close (X) button.</summary>
internal sealed class TopBar(Skin skin, bool closeButton = true)
{
    private readonly List<float> _tabWidths = []; // reused every frame
    private readonly List<(string Name, Rect Bounds)> _lastTabs = []; // where each tab was drawn last frame (for tests)

    /// <summary>Each tab's name and screen rectangle from the last draw (for tests).</summary>
    public IReadOnlyList<(string Name, Rect Bounds)> LastTabs => _lastTabs;

    private Theme t => skin.Theme;

    /// <summary>
    /// The close button in the bar that starts at <paramref name="bar"/>'s top. The drag strip stops short of it.
    /// Without the X (<see cref="MenuParts.CloseButton"/> off) it has no width, at the right margin.
    /// </summary>
    public Rect CloseButton(Rect bar)
    {
        var size = t.CloseButtonSize;
        var top = (t.TopBarHeight - size) * 0.5f; // vertically centred in the bar
        return closeButton
            ? new Rect(bar.Right - t.CloseButtonMargin - size, bar.Y + top, size, size)
            : new Rect(bar.Right - t.CloseButtonMargin, bar.Y + top, 0f, size);
    }

    private const float TabHeight = 28f;
    private const float TabPadding = 14f;

    /// <summary>
    /// Draws the bar. <paramref name="tab"/> changes when another tab is
    /// clicked. Returns true when the X was clicked.
    /// </summary>
    public bool Draw(Painter p, Rect bar, Page page, ref string? tab, bool blocked)
    {
        var x = bar.X + t.WorkspacePaddingX;
        var close = CloseButton(bar);
        var width = MathF.Max(0f, close.X - t.ItemInset - x);
        if (page.Tabs.Count > 0)
        {
            var tabsRight = close.X - t.ItemInset * 2f;
            var tabsLeft = DrawTabs(p, tabsRight, bar.Y + (t.TopBarHeight - TabHeight) * 0.5f, page, ref tab, blocked);
            width = MathF.Max(0f, tabsLeft - t.ItemInset - x); // wide tabs mustn't give the title a negative width
        }

        DrawBreadcrumb(p, new Rect(x, bar.Y + t.BreadcrumbTop, width, t.GroupLabelHeight), page);
        p.Text(TextStyle.Title, new Rect(x, bar.Y + t.PageTitleTop, width, 24f), page.Name, t.Ink);

        var closed = closeButton && DrawClose(p, close, bar);

        var lineY = bar.Y + t.TopBarHeight;
        p.Divider(new Vector2(bar.X, lineY), new Vector2(bar.Right, lineY), t.Line);
        return closed;
    }

    // A segmented strip, right-aligned against the close button. Returns its left edge.
    private float DrawTabs(Painter p, float right, float y, Page page, ref string? tab, bool blocked)
    {
        var current = tab ?? page.Tabs[0];
        var widths = _tabWidths;
        widths.Clear();
        var total = 0f;
        for (var i = 0; i < page.Tabs.Count; i++)
        {
            var name = page.Tabs[i];
            widths.Add(Painter.Measure(TextStyle.Caption, name).X + TabPadding * 2f);
            total += widths[^1];
        }

        var strip = new Rect(right - total - 4f, y, total + 4f, TabHeight);
        p.Fill(strip, t.Hover, t.FrameRadius);
        p.Border(strip, t.Line, t.FrameRadius);

        var x = strip.X + 2f;
        _lastTabs.Clear();
        for (var i = 0; i < page.Tabs.Count; i++)
        {
            var name = page.Tabs[i];
            var item = new Rect(x, strip.Y + 2f, widths[i], strip.H - 4f);
            _lastTabs.Add((name, item));
            var active = name == current;
            var hovered = false;
            if (!blocked && Interact.Clicked(page.TabIds[i], item, item, out hovered) && !active)
                tab = name;
            if (hovered && !active) Interact.HandCursor();

            if (active)
            {
                p.Fill(item, t.AccentTint, t.FrameRadius - 1f);
                p.Border(item, t.AccentLine, t.FrameRadius - 1f);
            }
            else if (hovered)
            {
                p.Fill(item, t.Hover, t.FrameRadius - 1f);
            }
            p.Text(TextStyle.Caption, item, name, active ? t.Ink : hovered ? t.Ink : t.Ink2, Align.Center);
            x += widths[i];
        }
        return strip.X;
    }

    // "COMBAT / AIMBOT".
    private void DrawBreadcrumb(Painter p, Rect line, Page page)
    {
        var x = line.X;
        if (page.GroupText is { } group)
        {
            var text = Host.LaniakeaContext.Current.Heading(page.Group!, group);
            p.Literal(TextStyle.Caption, line with { X = x, W = line.Right - x }, text, t.Ink3);
            x += Painter.MeasureLiteral(TextStyle.Caption, text).X + 6f;
            p.Text(TextStyle.Caption, line with { X = x, W = 10f }, "/", t.Line2);
            x += 14f;
        }

        p.Literal(TextStyle.Caption, line with { X = x, W = line.Right - x }, Host.LaniakeaContext.Current.Heading(page.Name, page.NameText), t.Ink3);
    }

    // The X stays clickable while a popup is open (the reference allows it too).
    private bool DrawClose(Painter p, Rect r, Rect visible)
    {
        var clicked = Interact.Clicked("##close", r, visible, out var hovered);
        if (hovered)
        {
            Interact.HandCursor();
            Tooltip.Show("Hide the menu; the overlay stays running");
        }

        p.Fill(r, hovered ? t.Hover : Vector4.Zero, t.FrameRadius);
        p.Border(r, hovered ? t.AccentLine : t.Line, t.FrameRadius);

        var colour = hovered ? t.Ink : t.Ink2;
        var cross = r.Inset(t.ItemInset);
        p.Line(cross.Min, cross.Max, colour, 1.2f);
        p.Line(new Vector2(cross.Right, cross.Y), new Vector2(cross.X, cross.Bottom), colour, 1.2f);
        return clicked;
    }
}
