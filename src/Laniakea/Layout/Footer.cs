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
            p.Divider(area.Min, new Vector2(area.Right, area.Y), t.Line);
        }

        var width = ResetWidth(area.W, Painter.Measure(TextStyle.Caption, "Reset").X,
            Painter.Measure(TextStyle.Caption, "Confirm").X, _armedUntil > Environment.TickCount64);
        var text = new Rect(area.X, area.Y + 11f, MathF.Max(0, area.W - width - 10f), 17f);
        if (interaction.Context.Bridge is { } bridge)
        {
            var status = bridge.Status;
            var chipWidth = Math.Min(text.W, Painter.Measure(TextStyle.Caption, status).X + 6);
            var chip = text with { X = text.Right - chipWidth, W = chipWidth };
            p.Text(TextStyle.Caption, chip, status, !bridge.IsAlive ? t.Danger : bridge.IsSyncing ? t.Accent2 : t.Ink2, Align.Right);
            if (bridge.ConnectionHelp is { } help && ImGui.IsMouseHoveringRect(chip.Min, chip.Max))
                Tooltip.Show(help);
            text = text with { W = Math.Max(0, text.W - chipWidth - 4) };
        }
        DrawStatus(p, text);
        if (file.CanReset)
            DrawReset(p, area, width);
    }

    // The status and a safe filename label; raw errors may contain local paths.
    private void DrawStatus(Painter p, Rect text)
    {
        if (!file.AutoSave)
        {
            p.Text(TextStyle.Caption, text, "Session only", t.Ink3);
            return;
        }

        // A failed save wins; a file that was broken at start-up stays flagged for the session.
        var problem = file.Problem ?? file.LoadProblem;
        var status = file.Status;
        p.Text(TextStyle.Caption, text, status, problem is not null ? t.Danger : t.Ink3);
        var nameX = text.X + Painter.Measure(TextStyle.Caption, status).X + 6f;
        p.Literal(TextStyle.Caption, text with { X = nameX, W = MathF.Max(0, text.Right - nameX) }, _fileName ??= Builtin.LogPage.SettingsPathLabel(file.Path!), t.Ink2);

        if (problem is not null && ImGui.IsMouseHoveringRect(text.Min, text.Max))
            Tooltip.Show(Builtin.LogPage.StorageProblemNotice(file, file.Problem is null));
    }

    internal static float ResetWidth(float available, float reset, float confirm, bool armed) =>
        MathF.Min(available, MathF.Max(armed ? 70f : 54f, MathF.Max(reset, confirm) + 18f));

    private void DrawReset(Painter p, Rect area, float width)
    {
        var now = Environment.TickCount64;
        if (_armedUntil != 0 && now > _armedUntil) _armedUntil = 0;
        var armed = _armedUntil != 0;

        var button = new Rect(area.Right - width, area.Y + 7f, width, 26f);
        var hovered = false;
        if (!interaction.PopupOpen && Interact.Released("##reset", button, button, out hovered))
        {
            if (armed && now - (_armedUntil - ArmMilliseconds) >= 300)
            {
                file.Reset(now);
                interaction.Reset(); // a keybind waiting for a key would otherwise keep the old value
                _armedUntil = 0;
                armed = false;
            }
            else if (!armed)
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
