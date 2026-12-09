using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>Which way a <see cref="Painter.Chevron"/> points.</summary>
public enum Direction
{
    /// <summary>‹</summary>
    Left,
    /// <summary>›</summary>
    Right,
    /// <summary>Up.</summary>
    Up,
    /// <summary>Down.</summary>
    Down,
}

// Chevrons drawn with lines (the fonts carry text, not arrow pictures).
public readonly partial struct Painter
{
    /// <summary>A small chevron <paramref name="size"/> pixels across, centred on <paramref name="centre"/>.</summary>
    public void Chevron(Vector2 centre, float size, Direction direction, Vector4 colour)
    {
        var h = size * 0.5f;
        var q = size * 0.25f;
        var (a, tip, b) = direction switch
        {
            Direction.Left => (new Vector2(q, -h), new Vector2(-q, 0), new Vector2(q, h)),
            Direction.Right => (new Vector2(-q, -h), new Vector2(q, 0), new Vector2(-q, h)),
            Direction.Up => (new Vector2(-h, q), new Vector2(0, -q), new Vector2(h, q)),
            _ => (new Vector2(-h, -q), new Vector2(0, q), new Vector2(h, -q)),
        };
        Line(centre + a, centre + tip, colour, 1.5f);
        Line(centre + tip, centre + b, colour, 1.5f);
    }
}
