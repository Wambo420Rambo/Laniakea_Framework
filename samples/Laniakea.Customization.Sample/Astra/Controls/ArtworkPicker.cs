using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>Picks the sidebar's artwork by looking at it: <c>[ArtworkPicker] public SidebarArtwork Artwork</c>.</summary>
public sealed class ArtworkPickerAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<ArtworkPickerControl>(line, file);

public sealed class ArtworkPickerControl : Control<SidebarArtwork>
{
    private const float LabelHeight = 34f;

    private static readonly (SidebarArtwork Artwork, string Text)[] Options =
        [(SidebarArtwork.Orbit, "Orbit"), (SidebarArtwork.Nebula, "Nebula"), (SidebarArtwork.Minimal, "Minimal")];

    public override bool Wide => true;

    public override float Height(Theme theme) => 244f;

    public override void Draw(ControlContext context, ref SidebarArtwork value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        painter.Text(TextStyle.Body, bounds with { H = LabelHeight }, context.Label, theme.Ink);

        var width = (bounds.W - theme.RowGap * (Options.Length - 1)) / Options.Length;
        for (var i = 0; i < Options.Length; i++)
        {
            var (artwork, text) = Options[i];
            var tile = new Rect(bounds.X + i * (width + theme.RowGap), bounds.Y + LabelHeight + 2f, width, bounds.H - LabelHeight - 2f);
            if (context.Clicked(tile, out var hovered, part: text)) value = artwork;

            var on = Anim.On(context, value == artwork, text);
            if (on > 0f) Neon.Glow(painter, tile, theme.Accent, 9f, on);
            AstraScene.Draw(painter, theme, tile, artwork, 9f);
            painter.Border(tile, Vector4.Lerp(hovered ? theme.AccentLine : theme.Line2, theme.Accent2, on), 9f, 1.4f);
            var name = new Rect(tile.X + 6f, tile.Bottom - 30f, tile.W - 12f, 24f);
            painter.Fill(name, theme.Surface, 6f);
            painter.Text(TextStyle.Caption, name, text, value == artwork ? theme.Ink : theme.Ink2, Align.Center);
        }
    }
}
