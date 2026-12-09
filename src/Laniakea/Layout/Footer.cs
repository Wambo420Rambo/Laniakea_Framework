using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Layout;

/// <summary>
/// Strip under the left column (reference form footer): where the settings
/// are saved, and Reset. Reset asks once ("Confirm", 3 s) before it puts
/// every setting back to its default.
/// </summary>
internal sealed class Footer(Skin skin, Interaction interaction, SettingsFile file)
{
    private Theme t => skin.Theme;

    public const float Height = 39f;
    private const long ArmMilliseconds = 3000;
    private long _armedUntil;
    private string? _fileName;

    public void Draw(Painter p, Rect area)
    {
        // On a background picture the footer gets a card-coloured strip so its text stays readable.
        if (skin.Background is not null)
        {
            p.Fill(area, t.Surface, t.CardRadius);
            area = new Rect(area.X + 10f, area.Y, area.W - 16f, area.H);
        }
        else
        {
            p.Line(area.Min, new Vector2(area.Right, area.Y), t.Line);
        }

        var text = new Rect(area.X, area.Y + 11f, area.W - 80f, 17f);
        DrawStatus(p, text);
        if (file.CanReset)
            DrawReset(p, area);
    }

    // "Saved  settings.json", "Session only", or "Not saved" with the reason as a tooltip.
    private void DrawStatus(Painter p, Rect text)
    {
        if (!file.AutoSave)
        {
            p.Text(TextStyle.Caption, text, "Session only", t.Ink3);
            return;
        }

        // A failed save wins; a file that was broken at start-up stays flagged for the session.
        var problem = file.Problem ?? file.LoadProblem;
        var status = file.Problem is not null ? "Not saved" : file.LoadProblem is not null ? "Old file broken" : "Saved";
        p.Text(TextStyle.Caption, text, status, problem is not null ? t.Danger : t.Ink3);
        var nameX = text.X + Painter.Measure(TextStyle.Caption, status).X + 6f;
        p.Text(TextStyle.Caption, text with { X = nameX, W = text.Right - nameX }, _fileName ??= Path.GetFileName(file.Path!), t.Ink2);

        if (problem is not null && ImGui.IsMouseHoveringRect(text.Min, text.Max))
            Tooltip.Show(problem);
    }

    private void DrawReset(Painter p, Rect area)
    {
        var now = Environment.TickCount64;
        if (_armedUntil != 0 && now > _armedUntil) _armedUntil = 0;
        var armed = _armedUntil != 0;

        var width = armed ? 70f : 54f;
        var button = new Rect(area.Right - width, area.Y + 7f, width, 26f);
        var hovered = false;
        if (!interaction.PopupOpen && Interact.Clicked("##reset", button, button, out hovered))
        {
            if (armed)
            {
                file.Reset(now);
                interaction.Reset(); // a keybind waiting for a key would otherwise keep the old value
                _armedUntil = 0;
                armed = false;
            }
            else
            {
                _armedUntil = now + ArmMilliseconds;
                armed = true;
            }
        }

        if (hovered)
        {
            Interact.HandCursor();
            Tooltip.Show(armed ? "Click again to reset every setting" : "Put every setting back to its default");
        }

        var fill = armed ? Painter.WithAlpha(t.Danger, 0.16f) : hovered ? t.AccentTint : Vector4.Zero;
        var border = armed ? Painter.WithAlpha(t.Danger, 0.60f) : hovered ? t.AccentLine : t.Line;
        p.Fill(button, fill, t.FrameRadius);
        p.Border(button, border, t.FrameRadius);
        p.Text(TextStyle.Caption, button, armed ? "Confirm" : "Reset", armed ? t.Danger : hovered ? t.Ink : t.Ink2, Align.Center);
    }
}
