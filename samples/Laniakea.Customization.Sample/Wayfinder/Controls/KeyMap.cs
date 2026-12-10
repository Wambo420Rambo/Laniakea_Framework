using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>The Controls page's picture: <c>[KeyMap] public ControlSettings Map => this;</c>.</summary>
public sealed class KeyMapAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<KeyMapControl>(line, file);

/// <summary>A view: the letter keys with the ones in use lit, and the mouse with its speed and direction.</summary>
public sealed class KeyMapControl : Control<ControlSettings>
{
    private const float Gap = 6f;

    private static readonly Key[][] KeyRows =
    [
        [Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P],
        [Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L],
        [Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M],
    ];

    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true;

    public override float Height(Theme theme) => 478f;

    public override void Draw(ControlContext context, ref ControlSettings value)
    {
        var (theme, painter, area) = (context.Theme, context.Painter, context.Bounds);
        var size = (area.W - Gap * 9f) / 10f;
        for (var row = 0; row < KeyRows.Length; row++)
            for (var i = 0; i < KeyRows[row].Length; i++)
            {
                var key = KeyRows[row][i];
                var lit = key == value.OpenMap.Key || key == value.ToggleHud.Key || key == value.ShowObjective.Key;
                var cap = new Rect(area.X + row * size * 0.4f + i * (size + Gap), area.Y + row * (size + 8f), size, size);
                KeycapControl.DrawCap(painter, theme, cap, Keys.Name(key), lit);
            }

        var line = new Rect(area.X, area.Y + 3f * (size + 8f) + 22f, area.W, 30f);
        DrawAction(painter, theme, line, "Open map", value.OpenMap);
        DrawAction(painter, theme, line with { Y = line.Y + 32f }, "Toggle HUD", value.ToggleHud);
        DrawAction(painter, theme, line with { Y = line.Y + 64f }, "Show objective", value.ShowObjective);
        DrawMouse(context, new Rect(area.X, line.Y + 112f, area.W, area.Bottom - line.Y - 112f), value);
    }

    private static void DrawAction(Painter painter, Theme theme, Rect line, string action, Bind bind)
    {
        painter.Diamond(new Vector2(line.X + 6f, line.Center.Y), 5f, theme.Accent);
        painter.Text(TextStyle.Caption, line with { X = line.X + 22f }, action, theme.Ink2);
        var name = Keys.Name(bind.Key);
        var (from, to) = (line.X + 34f + Painter.Measure(TextStyle.Caption, action).X, line.Right - Painter.Measure(TextStyle.Body, name).X - 12f);
        painter.Line(new Vector2(from, line.Center.Y + 1f), new Vector2(to, line.Center.Y + 1f), theme.Line2);
        painter.Text(TextStyle.Body, line, name, theme.Ink, Align.Right);
    }

    // The arrows grow with the sensitivity; the camera's vertical arrow turns around with Invert camera Y.
    private static void DrawMouse(ControlContext context, Rect area, ControlSettings value)
    {
        var (theme, painter) = (context.Theme, context.Painter);
        var reach = 34f + 7f * Anim.Toward(context.Id + ".speed", value.MouseSensitivity);
        var centre = new Vector2(area.X + area.W * 0.36f, area.Center.Y - 14f);
        var body = new Rect(centre.X - 24f, centre.Y - 36f, 48f, 72f);
        painter.Fill(body, theme.Surface3, 24f);
        painter.Border(body, theme.Ink2, 24f, 1.4f);
        painter.Line(new Vector2(centre.X, body.Y), new Vector2(centre.X, body.Y + 30f), theme.Ink3);
        painter.Fill(new Rect(centre.X - 3f, body.Y + 12f, 6f, 14f), theme.Accent, 3f);
        Arrow(painter, centre + new Vector2(28f, 0f), new Vector2(reach, 0f), theme.Accent);
        Arrow(painter, centre - new Vector2(28f, 0f), new Vector2(-reach, 0f), theme.Accent);

        painter.Text(TextStyle.Caption, new Rect(centre.X - 100f, centre.Y + 48f, 200f, 20f), "Mouse sensitivity", theme.Ink2, Align.Center);

        var camera = new Vector2(area.X + area.W * 0.84f, area.Center.Y - 14f);
        painter.Icon(Icon.Eye, new Rect(camera.X - 13f, camera.Y - 13f, 26f, 26f), theme.Ink2);
        Arrow(painter, camera + new Vector2(0f, value.InvertCameraY ? 18f : -18f), new Vector2(0f, value.InvertCameraY ? 32f : -32f), theme.Accent);
        painter.Text(TextStyle.Caption, new Rect(camera.X - 60f, centre.Y + 48f, 120f, 20f), "Camera Y", theme.Ink2, Align.Center);
    }

    private static void Arrow(Painter painter, Vector2 from, Vector2 way, Vector4 colour)
    {
        var direction = Vector2.Normalize(way);
        var side = new Vector2(-direction.Y, direction.X) * 6f;
        painter.Line(from, from + way - direction * 8f, colour, 2f);
        painter.ConvexFill([from + way, from + way - direction * 11f + side, from + way - direction * 11f - side], colour);
    }
}
