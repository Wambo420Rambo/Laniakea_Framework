using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>One plate per preset, with what is in it: <c>[PresetSelector] public LoadoutPreset Preset</c>.</summary>
public sealed class PresetSelectorAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<PresetSelectorControl>(line, file);

/// <summary>
/// Draws the plates and changes the value when one is clicked. It never writes the
/// slots: the property it edits fills them, and Laniakea UI sees, saves and undoes that change.
/// </summary>
public sealed class PresetSelectorControl : Control<LoadoutPreset>
{
    private const float PlateHeight = 130f;

    private static readonly (LoadoutPreset Preset, string Text)[] Plates =
        [(LoadoutPreset.Balanced, "Balanced"), (LoadoutPreset.Precision, "Precision"), (LoadoutPreset.Support, "Support")];

    // The whole width of the column, without a label.
    public override bool Wide => true;

    // The slots are saved; the preset follows from them.
    public override bool Saved => false;

    public override float Height(Theme theme) => Plates.Length * (PlateHeight + theme.RowGap) + theme.RowHeight;

    public override void Draw(ControlContext context, ref LoadoutPreset value)
    {
        var (theme, painter) = (context.Theme, context.Painter);
        var plate = context.Bounds with { H = PlateHeight };
        foreach (var (preset, text) in Plates)
        {
            // "part" tells the three clickable areas of this one control apart.
            if (context.Clicked(plate, out var hovered, part: text)) value = preset;

            var on = Anim.On(context, value == preset, text);
            Neon.Panel(painter, theme, plate, 10f, on, hovered);
            painter.Text(TextStyle.Body, new Rect(plate.X + 18f, plate.Y + 14f, plate.W - 36f, 22f), text, on > 0.5f || hovered ? theme.Ink : theme.Ink2);

            var (primary, secondary, utility) = Loadout.SlotsOf(preset);
            var ink = on > 0.5f ? theme.Accent2 : theme.Ink3;
            EquipmentArt.Draw(painter, new Rect(plate.X + 18f, plate.Y + 52f, 92f, 48f), primary, ink, theme.Surface2);
            EquipmentArt.Draw(painter, new Rect(plate.X + 136f, plate.Y + 57f, 72f, 40f), secondary, ink, theme.Surface2);
            EquipmentArt.Draw(painter, new Rect(plate.X + 232f, plate.Y + 57f, 72f, 40f), utility, ink, theme.Surface2);
            plate = plate with { Y = plate.Bottom + theme.RowGap };
        }

        // After a change by hand no plate is lit, so say what the loadout is now.
        var line = plate with { H = theme.RowHeight };
        painter.Text(TextStyle.Body, line, "Active preset", theme.Ink);
        painter.Text(TextStyle.Body, line, value.ToString(), theme.Accent2, Align.Right);
    }
}
