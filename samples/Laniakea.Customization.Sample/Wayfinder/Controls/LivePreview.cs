using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>The Gameplay page as the player would see it: <c>[LivePreview] public GameplaySettings Preview => this;</c>.</summary>
public sealed class LivePreviewAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<LivePreviewControl>(line, file);

/// <summary>A view: the traveller gets smaller as the camera moves back, the ring shows how far they reach, and shake blurs them.</summary>
public sealed class LivePreviewControl : Control<GameplaySettings>
{
    private readonly TextCache<int> _distance = new(value => $"Camera: {value} m");
    private readonly TextCache<int> _range = new(value => $"Range: {value} m");

    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true; // allows a get-only property

    public override float Height(Theme theme) => 276f;

    public override void Draw(ControlContext context, ref GameplaySettings value)
    {
        var (theme, painter, area) = (context.Theme, context.Painter, context.Bounds);
        var distance = Anim.Toward(context.Id + ".camera", value.CameraDistance);
        var metre = 190f / (distance + 2f); // pixels per metre where the traveller stands
        var foot = new Vector2(area.X + area.W * 0.36f, area.Bottom - 34f);

        painter.Fill(area, theme.Surface2, theme.CardRadius);
        SamplePictures.Cover(painter, SamplePictures.WayfinderView, area, theme.CardRadius);

        painter.PushClip(area.Inset(2f));
        var reach = Anim.Toward(context.Id + ".reach", value.InteractionRange) * metre;
        var ring = new Vector2(reach, reach * 0.3f); // a circle on the ground, seen from behind
        painter.EllipseFill(foot, ring, Painter.WithAlpha(theme.Accent, 0.22f), 64);
        painter.Ellipse(foot, ring, theme.Accent2, 2f, 64);

        // Shake draws the traveller again beside themselves, further out the stronger it is.
        var shake = new Vector2(value.ReduceCameraShake ? 0f : value.CameraShake * 0.14f, 0f);
        if (shake.X > 0f)
        {
            DrawTraveller(painter, foot - shake, metre, 0.25f);
            DrawTraveller(painter, foot + shake, metre, 0.25f);
        }
        DrawTraveller(painter, foot, metre, 1f);
        painter.PopClip();
        WayfinderShapes.Frame(painter, theme, area, theme.AccentLine);

        Neon.Value(painter, theme, new Rect(area.Right - 122f, area.Bottom - 42f, 110f, 30f), _distance.Get(value.CameraDistance));
        Neon.Value(painter, theme, new Rect(area.Right - 122f, area.Bottom - 78f, 110f, 30f), _range.Get(value.InteractionRange));
    }

    // About as tall as two and a half metres, staff included.
    private static void DrawTraveller(Painter painter, Vector2 foot, float metre, float opacity) =>
        SamplePictures.Stand(painter, SamplePictures.WayfinderCharacter, foot + new Vector2(0f, metre * 0.1f), metre * 6.2f, opacity);
}
