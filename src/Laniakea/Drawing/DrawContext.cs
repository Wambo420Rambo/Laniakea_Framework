using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// What <see cref="LaniakeaOptions.OnDraw"/> draws with, every frame, on the
/// full-screen overlay. The common shapes are here; <see cref="Painter"/>
/// has every one. Mouse input is on <see cref="Laniakea.Mouse"/>.
/// <code>OnDraw = draw =>
/// {
///     draw.Circle(draw.Screen / 2, 4, Theme.Rgb(0xFFFFFF));
///     draw.Picture("logo.gif", new Rect(20, 60, 64, 64)); // GIFs play
/// }</code>
/// </summary>
public readonly struct DrawContext
{
    internal DrawContext(Painter painter, Theme theme, Rect target)
    {
        Painter = painter;
        Theme = theme;
        Target = target;
    }

    /// <summary>Every drawing call: fills, borders, arcs, gradients, icons, images.</summary>
    public Painter Painter { get; }

    /// <summary>The menu's theme, for matching colours.</summary>
    public Theme Theme { get; }

    /// <summary>The overlay's size in pixels.</summary>
    public Vector2 Screen => Painter.ScreenSize;

    /// <summary>
    /// The game's picture (its window without the title bar), in the same
    /// pixels as everything else here: <c>draw.Dot(draw.Target.Center, 3, colour)</c>
    /// marks the middle of the game. The whole overlay when
    /// <see cref="LaniakeaOptions.Target"/> isn't set (or the game isn't found yet).
    /// </summary>
    public Rect Target { get; }

    /// <summary>A picture file (PNG, JPG, BMP, or a GIF, which plays) stretched over <paramref name="area"/>. Nothing until it has loaded.</summary>
    public void Picture(string path, Rect area, float radius = 0f, float opacity = 1f)
    {
        if (Pictures.TryGet(path, out var texture, out var size)) Painter.Image(area, texture, size, radius, opacity);
    }

    /// <summary>Text at <paramref name="position"/>, with a dark outline so it reads on any background.</summary>
    public void Text(Vector2 position, string text, Vector4 colour, float size = 0f, Align align = Align.Left) =>
        Painter.TextAt(position, text, colour, size, align);

    /// <summary>A straight line.</summary>
    public void Line(Vector2 from, Vector2 to, Vector4 colour, float thickness = 1f) => Painter.Line(from, to, colour, thickness);

    /// <summary>A circle outline.</summary>
    public void Circle(Vector2 centre, float radius, Vector4 colour, float thickness = 1f) => Painter.Circle(centre, radius, colour, thickness);

    /// <summary>A filled circle.</summary>
    public void Dot(Vector2 centre, float radius, Vector4 colour) => Painter.CircleFill(centre, radius, colour);

    /// <summary>A rectangle, filled.</summary>
    public void Box(Rect area, Vector4 colour, float radius = 0f) => Painter.Fill(area, colour, radius);

    /// <summary>A rectangle outline.</summary>
    public void Frame(Rect area, Vector4 colour, float radius = 0f, float thickness = 1f) => Painter.Border(area, colour, radius, thickness);

    /// <summary>A filled shape through <paramref name="points"/> (any shape, concave too).</summary>
    public void Polygon(ReadOnlySpan<Vector2> points, Vector4 colour) => Painter.PolygonFill(points, colour);

    /// <summary>Lines through <paramref name="points"/>; <paramref name="closed"/> joins the last to the first.</summary>
    public void Lines(ReadOnlySpan<Vector2> points, Vector4 colour, float thickness = 1f, bool closed = false) =>
        Painter.Polyline(points, colour, thickness, closed);

    /// <summary>
    /// Only draws inside <paramref name="area"/> until the result is disposed.
    /// <code>using (draw.Clip(radar)) { ... }</code>
    /// </summary>
    public ClipScope Clip(Rect area)
    {
        Painter.PushClip(area);
        return new ClipScope(Painter);
    }

    /// <summary>Ends a <see cref="Clip"/> when disposed.</summary>
    public readonly struct ClipScope : IDisposable
    {
        private readonly Painter _painter;

        internal ClipScope(Painter painter) => _painter = painter;

        /// <summary>Ends the clip.</summary>
        public void Dispose() => _painter.PopClip();
    }
}
