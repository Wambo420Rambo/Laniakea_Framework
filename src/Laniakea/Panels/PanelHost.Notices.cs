using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Panels;

// The watermark and the notifications: always-on HUD pieces beside the menu.
internal sealed partial class PanelHost
{
    /// <summary>The watermark, where the user dragged it (or the top-left corner).</summary>
    public void DrawWatermark(bool menuOpen, string title, float scale, TextCache<(int, int, int, int)> text, FrameTimer? times)
    {
        var state = _watermark.Value;
        var box = Watermark.Draw(new Painter(ImGui.GetBackgroundDrawList()), skin.Theme, title, scale, text, times, new Vector2(state.X, state.Y));
        if (!menuOpen || state.Locked) return;
        Begin("##panel.Watermark", box, true);
        if (Drag("##panel.drag.Watermark", box, out var moved))
            _watermark.Value = state with { X = MathF.Max(0f, state.X + moved.X), Y = MathF.Max(0f, state.Y + moved.Y), Moved = true };
        ImGui.End();
    }

    /// <summary>The open dialog (on top of the menu), then the notifications; while the menu is open, a box the user drags to say where they appear.</summary>
    public void DrawNotices(bool menuOpen)
    {
        _modals.Draw(menuOpen);
        var display = ImGui.GetIO().DisplaySize;
        var state = _notices.Value;
        // Only "Custom" uses (and shows) the box the user drags; a corner ignores it.
        var custom = Notifications.Corner == ScreenCorner.Custom;
        Vector2? anchor = !custom ? null : state.Moved ? new Vector2(state.X, state.Y) : Notifications.CornerAnchor(display);
        Notifications.Draw(new Painter(ImGui.GetForegroundDrawList()), skin.Theme, display, anchor);
        if (!menuOpen || state.Locked || !custom) return;

        var at = anchor!.Value;
        var box = Notifications.Placeholder(at, display);
        var t = skin.Theme;
        Begin("##panel.Notifications", box, true);
        var p = new Painter(ImGui.GetWindowDrawList());
        p.Border(box, t.AccentLine, t.CardRadius);
        p.Text(TextStyle.Caption, box, "Notifications", t.Ink3, Align.Center);
        if (Drag("##panel.drag.Notifications", box, out var moved))
        {
            at += moved;
            _notices.Value = state with { X = Math.Clamp(at.X, 0f, display.X), Y = Math.Clamp(at.Y, 0f, display.Y), Moved = true };
        }

        ImGui.End();
    }
}
