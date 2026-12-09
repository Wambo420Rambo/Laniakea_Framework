using System.Numerics;

namespace Laniakea.Rendering;

/// <summary>An axis-aligned rectangle in screen pixels.</summary>
public readonly record struct Rect(float X, float Y, float W, float H)
{
    /// <summary>The rectangle between two corners, in either order: <c>Rect.FromPoints(head, feet)</c>.</summary>
    public static Rect FromPoints(Vector2 a, Vector2 b)
    {
        var min = Vector2.Min(a, b);
        var max = Vector2.Max(a, b);
        return new Rect(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    /// <summary>The top-left corner.</summary>
    public Vector2 Min => new(X, Y);
    /// <summary>The bottom-right corner.</summary>
    public Vector2 Max => new(X + W, Y + H);
    /// <summary>(W, H).</summary>
    public Vector2 Size => new(W, H);
    /// <summary>The middle point.</summary>
    public Vector2 Center => new(X + W * 0.5f, Y + H * 0.5f);
    /// <summary>X + W.</summary>
    public float Right => X + W;
    /// <summary>Y + H.</summary>
    public float Bottom => Y + H;
    /// <summary>True if the width or height is 0 or less.</summary>
    public bool IsEmpty => W <= 0f || H <= 0f;

    /// <summary>Shrinks every side by <paramref name="amount"/> (negative grows).</summary>
    public Rect Inset(float amount) => new(X + amount, Y + amount, W - amount * 2f, H - amount * 2f);

    /// <summary>The same rectangle moved by (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public Rect Offset(float x, float y) => new(X + x, Y + y, W, H);

    /// <summary>True if the point is inside (edges included).</summary>
    public bool Contains(Vector2 point) => point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    /// <summary>The part of this rectangle inside <paramref name="other"/> (empty if none).</summary>
    public Rect Intersect(Rect other)
    {
        var x = MathF.Max(X, other.X);
        var y = MathF.Max(Y, other.Y);
        return new Rect(x, y, MathF.Max(0f, MathF.Min(Right, other.Right) - x), MathF.Max(0f, MathF.Min(Bottom, other.Bottom) - y));
    }
}
