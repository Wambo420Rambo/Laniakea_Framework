using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea;

// Tree nodes and right-click menus.
public sealed partial class Ui
{
    private int _treeDepth;
    private static readonly object Opened = true, Shut = false; // boxed once, so a node's state costs nothing a frame

    /// <summary>
    /// A tree node that opens and closes on click. While it is open, draw its
    /// children and then call <see cref="TreeEnd"/>; they are indented under it.
    /// <code>if (ui.Tree("Players")) { ui.Text("Alice"); ui.TreeEnd(); }</code>
    /// </summary>
    public bool Tree(string label, bool openAtFirst = false, string? id = null)
    {
        var widget = Get(id ?? label, "tree");
        var open = widget.State as bool? ?? openAtFirst;
        var t = Theme;
        var line = Next(t.RowHeight - 6f);
        var context = Context(line, widget, label);
        if (context.Clicked(line, out var hovered)) open = !open;
        widget.State = open ? Opened : Shut;
        if (hovered) Painter.Fill(line, t.Hover, t.FrameRadius);
        Painter.Chevron(new Vector2(line.X + 8f, line.Center.Y), 8f, open ? Direction.Down : Direction.Right, t.Ink3);
        Painter.Text(TextStyle.Body, new Rect(line.X + 20f, line.Y, line.W - 20f, line.H), label, hovered ? t.Ink : t.Ink2);
        if (!open) return false;

        _treeDepth++;
        (_x, _width) = (_x + t.ListIndent, _width - t.ListIndent);
        return true;
    }

    /// <summary>Ends the children of the last open <see cref="Tree"/> node.</summary>
    public void TreeEnd()
    {
        if (_treeDepth == 0) throw new InvalidOperationException("TreeEnd without an open Tree node");
        _treeDepth--;
        (_x, _width) = (_x - Theme.ListIndent, _width + Theme.ListIndent);
    }

    /// <summary>
    /// A menu that opens where the user right-clicks the last widget drawn.
    /// Returns the index of the item they pick, on that frame; otherwise -1.
    /// <paramref name="id"/> names the menu (unique on the page).
    /// <code>ui.Text(player.Name);
    /// switch (ui.ContextMenu("player", PlayerActions)) { case 0: ...; case 1: ...; }</code>
    /// </summary>
    public int ContextMenu(string id, IReadOnlyList<string> items)
    {
        var target = _last;
        var widget = Get(id, "menu");
        var context = Context(target, widget, "");
        var mouse = ImGui.GetIO().MousePos;
        if (!_interaction.PopupOpen && ImGui.IsMouseClicked(ImGuiMouseButton.Right) && ImGui.IsWindowHovered()
            && target.Contains(mouse) && _visible.Contains(mouse))
        {
            widget.State = mouse;
            context.OpenPopup();
        }
        if (!context.PopupOpen || widget.State is not Vector2 at) return -1;

        var t = Theme;
        const float Item = 26f;
        var width = 120f;
        foreach (var item in items) width = MathF.Max(width, Painter.Measure(TextStyle.Body, item).X + 28f);
        using var popup = context.Popup(new Rect(at.X, at.Y, width, items.Count * Item + 8f));
        var picked = -1;
        var list = new Rect(popup.Bounds.X + 4f, popup.Bounds.Y + 4f, width - 8f, items.Count * Item);
        var clicked = popup.Clicked(list, out var over, "items");
        for (var i = 0; i < items.Count; i++)
        {
            var row = new Rect(list.X, list.Y + i * Item, list.W, Item);
            var hovered = over && row.Contains(popup.Mouse);
            if (clicked && hovered) picked = i;
            if (hovered) popup.Painter.Fill(row, t.HoverStrong, t.BadgeRadius);
            popup.Painter.Text(TextStyle.Body, new Rect(row.X + 10f, row.Y, row.W - 20f, row.H), items[i], hovered ? t.Ink : t.Ink2);
        }
        if (picked >= 0) popup.Close();
        return picked;
    }
}
