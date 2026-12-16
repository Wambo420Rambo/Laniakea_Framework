using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea.Panels;

/// <summary>
/// Draws the current dialog: the screen dims and takes every click, and the
/// dialog sits centred on top. Esc closes it. Waits while the menu is closed.
/// </summary>
internal sealed class ModalHost(Modals modals, Skin skin, Interaction interaction)
{
    private const float Width = 400f;

    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoBackground;

    public void Draw(bool menuOpen)
    {
        if (!menuOpen || modals.Current is not { } dialog) return;
        var t = skin.Theme;
        var display = ImGui.GetIO().DisplaySize;

        Begin("##modal.dim", new Rect(0, 0, display.X, display.Y));
        new Painter(ImGui.GetWindowDrawList()).Fill(new Rect(0, 0, display.X, display.Y), t.Scrim);
        ImGui.End();

        var box = new Rect(MathF.Round((display.X - Width) * 0.5f), MathF.Round((display.Y - dialog.Height) * 0.5f), Width, dialog.Height);
        Begin("##modal", box);
        var p = new Painter(ImGui.GetWindowDrawList());
        p.Fill(box, t.Popup, t.CardRadius);
        p.Border(box, t.Line2, t.CardRadius);
        p.Fill(new Rect(box.X, box.Y, box.W, 2f), t.Accent, t.CardRadius, Corners.Top);
        p.Text(TextStyle.Title, new Rect(box.X + 18f, box.Y + 12f, box.W - 36f, 26f), dialog.Title, t.Ink);

        var content = new Rect(box.X + 18f, box.Y + 46f, box.W - 36f, 0f);
        var ui = dialog.Ui ??= new Ui(skin, interaction, "modal." + dialog.GetHashCode());
        ui.Begin(p, content, new Rect(0, 0, display.X, display.Y));
        var clips = p.ClipDepth;
        try
        {
            dialog.Body(ui, dialog.Close);
        }
        catch (Exception error)
        {
            p.PopClipsTo(clips);
            Host.Faults.Report($"Dialog \"{dialog.Title}\"", error);
        }

        dialog.Height = MathF.Max(80f, 46f + ui.End(content) + 16f);
        if ((ImGui.IsKeyPressed(ImGuiKey.Escape) || ImGui.IsKeyPressed(ImGuiKey.GamepadFaceRight, false)) && !interaction.PopupOpen) dialog.Closed = true;
        ImGui.End();
    }

    // Each frame both windows take the focus, so nothing under them gets clicks.
    private static void Begin(string id, Rect rect)
    {
        ImGui.SetNextWindowPos(rect.Min, ImGuiCond.Always);
        ImGui.SetNextWindowSize(rect.Size, ImGuiCond.Always);
        ImGui.SetNextWindowFocus();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.Begin(id, Flags);
        ImGui.PopStyleVar(2);
    }
}
