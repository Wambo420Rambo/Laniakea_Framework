using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Layout;

/// <summary>
/// One row: label on the left (with a cog when the row has options, and a
/// tooltip when it has a description), control on the right. A wide control
/// gets the whole row and no label. A row turned off by <c>EnableIf</c> draws dimmed.
/// </summary>
internal sealed class RowView(Interaction interaction)
{
    /// <summary>How far options are indented under their row.</summary>
    public const float OptionIndent = 14f;

    private const float LabelGap = 6f;
    private const float CogSize = 18f;
    private const float HotkeyWidth = 64f;

    private Theme t = new();

    public void Draw(Painter p, Rect row, Row model, Rect visible, Theme theme)
    {
        t = theme;
        var enabled = model.Enabled;
        var labelPainter = enabled ? p : p.Faded(ControlContext.DisabledOpacity);
        var slot = row;
        if (!model.Control.LayoutWide(model.Label))
        {
            slot = ControlSlot(row);
            DrawLabel(labelPainter, new Rect(row.X, row.Y, slot.X - LabelGap - row.X, t.RowHeight), model, visible);
        }

        if (model.Hotkey is { } hotkey)
        {
            var chip = new Rect(slot.Right - HotkeyWidth, slot.Y + 4f, HotkeyWidth, slot.H - 8f);
            slot = slot with { W = slot.W - HotkeyWidth - LabelGap };
            DrawHotkey(p, chip, model, hotkey, visible, enabled);
        }

        var context = new ControlContext(p, t, slot, model.ControlId, interaction, visible, model.Member?.Name ?? model.Id, enabled, row: model);
        var clips = p.ClipDepth;
        try
        {
            model.Control.Draw(context, model.Member);
        }
        catch (Exception error)
        {
            p.PopClipsTo(clips);
            Host.Faults.Report($"Row \"{model.Label}\"", error); // a broken (custom) control doesn't take the menu down
        }
    }

    // The hotkey's key chip at the right end of the row; click it, then press a key.
    private void DrawHotkey(Painter p, Rect chip, Row model, Hotkey hotkey, Rect visible, bool enabled)
    {
        var context = new ControlContext(p, t, chip, model.HotkeyId, interaction, visible, model.Member?.Name ?? model.Id, enabled, row: model);
        var key = hotkey.Key;
        hotkey.Chip.Draw(context, ref key);
        if (key == hotkey.Key) return;
        hotkey.Key = key;
        context.Changed();
    }

    internal static float LabelWidth(float available, bool hasOptions) =>
        MathF.Max(0, available - (hasOptions ? CogSize + LabelGap : 0f));

    private void DrawLabel(Painter p, Rect box, Row model, Rect visible)
    {
        var measured = Painter.Measure(TextStyle.Body, model.Label).X;
        var available = LabelWidth(box.W, model.Options.Count > 0);
        var width = MathF.Min(measured, available);
        var clipped = measured > available;
        var labelBox = box with { W = available };
        if (clipped && available >= 14f)
        {
            labelBox = labelBox with { W = available - 14f };
            p.Literal(TextStyle.Body, box with { X = labelBox.Right, W = 14f }, "…", t.Ink);
        }
        p.Text(TextStyle.Body, labelBox, model.Label, t.Ink);
        var reset = interaction.CanResetRows && model.Saved && model.Store == Rows.UserStore && model.Enabled;
        var overLabel = !interaction.PopupOpen && new Rect(box.X, box.Y, width, box.H).Intersect(visible)
            .Contains(ImGui.GetIO().MousePos) && ImGui.IsWindowHovered();
        if (overLabel)
        {
            if (reset && ImGui.IsMouseClicked(ImGuiMouseButton.Right)) interaction.ResetRequested = model;
            if (clipped || model.Description is not null || reset)
                Tooltip.ShowLabel(clipped ? model.Label : null, model.Description, reset);
        }
        var x = box.X + width + LabelGap;

        if (model.Options.Count > 0 && x + CogSize <= box.Right)
        {
            DrawCog(p, new Rect(x, box.Center.Y - CogSize * 0.5f, CogSize, CogSize), model, visible);
            x += CogSize + LabelGap;
        }

        if (!clipped && model.Description is { } description)
        {
            var hover = new Rect(box.X, box.Y, MathF.Min(x, box.Right) - box.X, box.H);
            if (x + 8f <= box.Right)
                p.CircleFill(new Vector2(x + 2f, box.Center.Y - 4f), 1.6f, t.Ink3, 8);
            if (!overLabel && !interaction.PopupOpen && hover.Intersect(visible).Contains(ImGui.GetIO().MousePos) && ImGui.IsWindowHovered())
                Tooltip.Show(description);
        }
    }

    // ⚙ opens and closes the row's options. Accent while open.
    private void DrawCog(Painter p, Rect cog, Row model, Rect visible)
    {
        var hovered = false;
        if (!interaction.PopupOpen && model.Enabled && Interact.Clicked(model.CogId, cog, visible, out hovered))
            model.Expanded = !model.Expanded;
        if (hovered)
        {
            Interact.HandCursor();
            Tooltip.Show(model.Expanded ? "Hide options" : "Show options");
        }

        if (model.Expanded || hovered)
            p.Fill(cog, model.Expanded ? t.AccentTint : t.Hover, t.FrameRadius);
        p.Icon(Icon.Gear, cog.Inset(2.5f), model.Expanded ? t.Accent2 : hovered ? t.Ink : t.Ink3);
    }

    /// <summary>Right-aligned; never wider than 60 % of the row, so narrow cards keep room for the label.</summary>
    private Rect ControlSlot(Rect row)
    {
        var width = MathF.Min(t.ControlWidth, row.W * 0.6f);
        return new Rect(row.Right - width, row.Y, width, row.H);
    }
}
