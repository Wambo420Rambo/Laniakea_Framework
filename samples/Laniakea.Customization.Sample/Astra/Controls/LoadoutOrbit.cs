using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>The Overview page's picture: the operator, with the three equipped items in orbit.</summary>
public sealed class LoadoutOrbitAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<LoadoutOrbitControl>(line, file);

/// <summary>A view: the items come from the loadout, and the orbit stands still when Motion effects is off.</summary>
public sealed class LoadoutOrbitControl : Control<AstraSettings>
{
    private const long MillisecondsPerTurn = 90_000;

    private static readonly LoadoutSlot[] Slots = [LoadoutSlot.Primary, LoadoutSlot.Secondary, LoadoutSlot.Utility];

    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true; // allows a get-only property

    public override float Height(Theme theme) => 462f;

    public override void Draw(ControlContext context, ref AstraSettings value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var centre = bounds.Center;
        var orbit = bounds.W * 0.5f - 46f;

        for (var layer = 12; layer >= 1; layer--)
            painter.CircleFill(centre, orbit * 0.085f * layer, Painter.WithAlpha(theme.Accent, 0.014f), 64);
        painter.Circle(centre, orbit * 0.68f, theme.Line2, 1f, 96);
        painter.Circle(centre, orbit, theme.AccentLine, 1.2f, 128);
        DrawScale(painter, theme, centre, orbit + 12f);
        AstraScene.Portrait(painter, theme, centre, orbit * 0.56f);

        var turn = value.Appearance.MotionEffects ? Environment.TickCount64 % MillisecondsPerTurn * MathF.Tau / MillisecondsPerTurn : 0f;
        for (var i = 0; i < Slots.Length; i++)
        {
            var angle = turn - MathF.PI * 0.5f + i * MathF.Tau / Slots.Length;
            DrawItem(painter, theme, centre + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * orbit, value.Loadout.ItemIn(Slots[i]));
        }
    }

    // Degree marks around the orbit, like on an instrument.
    private static void DrawScale(Painter painter, Theme theme, Vector2 centre, float radius)
    {
        const int Marks = 72;
        for (var i = 0; i < Marks; i++)
        {
            var direction = new Vector2(MathF.Cos(i * MathF.Tau / Marks), MathF.Sin(i * MathF.Tau / Marks));
            var big = i % 6 == 0;
            painter.Line(centre + direction * radius, centre + direction * (radius + (big ? 10f : 4f)), big ? theme.Ink3 : theme.Line2);
        }
    }

    private static void DrawItem(Painter painter, Theme theme, Vector2 centre, string item)
    {
        painter.CircleFill(centre, 41f, theme.Surface2, 48);
        painter.CircleFill(centre, 35f, theme.Surface3, 48);
        Neon.Glow(painter, new Rect(centre.X - 35f, centre.Y - 35f, 70f, 70f), theme.Accent, 35f, 0.8f, 5);
        painter.Circle(centre, 35f, theme.Accent2, 1.4f, 48);
        EquipmentArt.Draw(painter, new Rect(centre.X - 25f, centre.Y - 16f, 50f, 32f), item, theme.Ink, theme.Surface3);
    }
}
