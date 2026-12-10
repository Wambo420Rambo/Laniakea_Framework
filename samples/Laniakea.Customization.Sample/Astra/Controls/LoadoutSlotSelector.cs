using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>
/// Three tiles that show what is in each slot and pick the one to edit. The control needs the
/// other members of <see cref="Loadout"/> too, so the attribute hands it the object it is on.
/// </summary>
public sealed class LoadoutSlotSelectorAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute(line, file)
{
    public override Control CreateControl(Type valueType) =>
        throw new NotSupportedException("only works on a member of Loadout");

    public override Control CreateControl(Type valueType, object owner)
    {
        RequireType(valueType, typeof(LoadoutSlot));
        return owner is Loadout loadout ? new LoadoutSlotSelectorControl(loadout) : CreateControl(valueType);
    }
}

/// <summary>Edits which slot is selected. The page's steppers follow it with <c>ShowIf</c>.</summary>
public sealed class LoadoutSlotSelectorControl(Loadout loadout) : Control<LoadoutSlot>
{
    private const float TileHeight = 130f;

    private static readonly (LoadoutSlot Slot, string Text)[] Tiles =
        [(LoadoutSlot.Primary, "Primary"), (LoadoutSlot.Secondary, "Secondary"), (LoadoutSlot.Utility, "Utility")];

    public override bool Wide => true;

    // Which tile is open isn't a setting: it starts on Primary every time.
    public override bool Saved => false;

    public override float Height(Theme theme) => Tiles.Length * TileHeight + (Tiles.Length - 1) * theme.RowGap;

    public override void Draw(ControlContext context, ref LoadoutSlot value)
    {
        var (theme, painter) = (context.Theme, context.Painter);
        var tile = context.Bounds with { H = TileHeight };
        foreach (var (slot, text) in Tiles)
        {
            if (context.Clicked(tile, out var hovered, part: text)) value = slot;
            var on = Anim.On(context, value == slot, text);

            Neon.Panel(painter, theme, tile, 10f, on, hovered);

            var item = loadout.ItemIn(slot);
            painter.Text(TextStyle.Caption, new Rect(tile.X + 20f, tile.Y + 36f, 150f, 20f), text, on > 0.5f ? theme.Accent2 : theme.Ink2);
            painter.TextAt(new Vector2(tile.X + 20f, tile.Y + 60f), item, on > 0.5f ? theme.Ink : theme.Ink2, 18f, outline: false);
            EquipmentArt.Draw(painter, new Rect(tile.Right - 136f, tile.Y + 22f, 120f, tile.H - 44f), item, on > 0.5f ? theme.Ink : theme.Ink3, theme.Surface2);
            tile = tile with { Y = tile.Bottom + theme.RowGap };
        }
    }
}
