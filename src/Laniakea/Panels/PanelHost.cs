using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Input;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Panels;

/// <summary>
/// Draws the developer's panels and Laniakea UI's two built-in ones (the watermark
/// and the notifications). Each is its own ImGui window, made before the
/// menu's. Whichever the user clicked last (a panel or the menu) is in front.
/// While the menu is open, unlocked panels drag by their title and resize
/// from the corner.
/// </summary>
internal sealed partial class PanelHost
{
    private readonly PanelList panels;
    private readonly Skin skin;
    private readonly Interaction interaction;

    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoBackground;

    private const float Grip = 14f;

    private readonly Saved<PanelState> _watermark;
    private readonly Saved<PanelState> _notices;
    private readonly ModalHost _modals;

    /// <param name="pages">Laniakea UI's own pages, whose Theme page opens the colour editor as a panel.</param>
    public PanelHost(PanelList panels, SavedValues values, Skin skin, Interaction interaction, Builtin.MenuPages? pages = null)
    {
        this.panels = panels;
        this.skin = skin;
        this.interaction = interaction;
        _watermark = values.Get("panel.Watermark", new PanelState(Watermark.Home.X, Watermark.Home.Y, 0f, 0f));
        _notices = values.Get("panel.Notifications", new PanelState(0f, 0f, 0f, 0f));
        _modals = new ModalHost(panels.Modals, skin, interaction);
        if (pages is null) return;
        pages.OpenEditor = () => Theming.ThemeEditor.Open(panels, pages);
        pages.CloseEditor = () => panels.Remove(Theming.ThemeEditor.PanelName);
    }

    public void Draw(bool menuOpen, Func<bool>? drawingStopped = null)
    {
        var all = panels.All;
        for (var i = 0; i < all.Length && drawingStopped?.Invoke() != true; i++) DrawPanel(all[i], menuOpen);
    }

    private void DrawPanel(Panel panel, bool menuOpen)
    {
        var state = panel.State;
        var initial = state;
        if (!state.Visible || (!menuOpen && !panel.ShowsWhenClosed)) return;
        var t = skin.Theme;
        var (titleHeight, padding) = (t.PanelTitleHeight, t.PanelPadding);
        var rect = Clamp(new Rect(state.X, state.Y, state.W, state.H));
        var interactive = menuOpen || !panel.ClickThrough;
        if (panel.Raise)
        {
            ImGui.SetNextWindowFocus();
            panel.Raise = false;
        }
        Begin(panel.WindowId, rect, interactive);
        var p = new Painter(ImGui.GetWindowDrawList());
        var framed = menuOpen || panel.FrameWhenClosed; // the box and title, or only the content (a HUD over the game)
        if (panel.Background && framed)
        {
            p.Fill(rect, t.Surface, t.CardRadius);
            p.Border(rect, t.Line, t.CardRadius);
        }

        var top = rect.Y + padding;
        var drag = new Rect(rect.X, rect.Y, rect.W, panel.ShowTitle ? titleHeight : 8f);
        if (panel.ShowTitle)
        {
            if (framed)
            {
                p.Text(TextStyle.Caption, new Rect(rect.X + padding, rect.Y, rect.W - padding * 2f - titleHeight, titleHeight), panel.Name, t.Ink2);
                p.Line(new Vector2(rect.X + 1f, rect.Y + titleHeight), new Vector2(rect.Right - 1f, rect.Y + titleHeight), t.Line);
            }

            // The content keeps its place whether the title band is drawn or not: closing the
            // menu hides the band but must not shift a HUD (a radar) up by its height.
            top = rect.Y + titleHeight + 6f;
        }

        if (menuOpen && panel.Closable && panel.ShowTitle && CloseButton(panel.CloseId, new Rect(rect.Right - titleHeight, rect.Y, titleHeight, titleHeight), p, t))
            state = state with { Visible = false };

        if (menuOpen && !state.Locked)
        {
            drag = drag with { W = drag.W - (panel.Closable && panel.ShowTitle ? titleHeight : 0f) };
            if (!panel.ShowTitle) p.Fill(drag, t.AccentTint, t.CardRadius, Corners.Top);
            if (Drag(panel.DragId, drag, out var moved))
                state = state with { X = state.X + moved.X, Y = state.Y + moved.Y, Moved = true };
            if (panel.Resizable)
            {
                var grip = new Rect(rect.Right - Grip, rect.Bottom - Grip, Grip, Grip);
                for (var k = 1; k <= 2; k++)
                    p.Line(new Vector2(grip.Right - 3f - k * 4f, grip.Bottom - 3f), new Vector2(grip.Right - 3f, grip.Bottom - 3f - k * 4f), t.Ink3);
                if (Drag(panel.SizeId, grip, out var grown))
                    state = state with { W = MathF.Max(80f, state.W + grown.X), H = MathF.Max(40f, state.H + grown.Y) };
            }
        }

        var content = new Rect(rect.X + padding, top, rect.W - padding * 2f, rect.Bottom - padding - top);
        p.PushClip(rect);
        var ui = panel.Ui ??= new Ui(skin, interaction, panel.WindowId);
        ui.Begin(p, content, content);
        Faults.Body(p, panel.Draw, ui, "Panel", panel.Name);
        ui.End(content);
        p.PopClip();
        ImGui.End();
        if (state == initial) return;
        // Merge only the fields this frame changed: a Visible/Position set from another thread is not clobbered.
        var closed = initial.Visible && !state.Visible;
        panel.Merge(initial, state);
        if (closed) panel.Closed?.Invoke();
    }

    private static bool CloseButton(string id, Rect area, Painter p, Theme t)
    {
        var clicked = Interact.Clicked(id, area, area, out var hovered);
        var c = area.Center;
        const float r = 4f;
        var ink = hovered ? t.Ink : t.Ink3;
        p.Line(new Vector2(c.X - r, c.Y - r), new Vector2(c.X + r, c.Y + r), ink, 1.5f);
        p.Line(new Vector2(c.X - r, c.Y + r), new Vector2(c.X + r, c.Y - r), ink, 1.5f);
        return clicked;
    }


    private static void Begin(string id, Rect rect, bool interactive)
    {
        ImGui.SetNextWindowPos(rect.Min, ImGuiCond.Always);
        ImGui.SetNextWindowSize(rect.Size, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.Begin(id, interactive ? Flags : Flags | ImGuiWindowFlags.NoInputs);
        ImGui.PopStyleVar();
    }

    // An invisible button over the area: how far the mouse moved while it is held.
    private static bool Drag(string id, Rect area, out Vector2 moved)
    {
        ImGui.SetCursorScreenPos(area.Min);
        ImGui.InvisibleButton(id, new Vector2(MathF.Max(1f, area.W), MathF.Max(1f, area.H)));
        var active = ImGui.IsItemActive();
        if (active || ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
        moved = ImGui.GetIO().MouseDelta;
        return active && moved != Vector2.Zero;
    }

    // Keeps at least part of the panel on screen.
    private static Rect Clamp(Rect rect)
    {
        var display = ImGui.GetIO().DisplaySize;
        var x = Math.Clamp(rect.X, -rect.W + 40f, MathF.Max(0f, display.X - 40f));
        var y = Math.Clamp(rect.Y, 0f, MathF.Max(0f, display.Y - 24f));
        return rect with { X = x, Y = y };
    }
}
