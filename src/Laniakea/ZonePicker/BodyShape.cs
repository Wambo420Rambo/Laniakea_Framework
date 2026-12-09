using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// The fixed geometry of the 140 × 356 mannequin, in model space (the
/// frame's top-left is 0, 0): head ellipse, neck plate, torso outline, limbs
/// as round strokes. Made once; nothing here changes.
/// </summary>
internal static class BodyShape
{
    public const float Width = 140f;
    public const float Height = 356f;

    public const float TorsoTop = 60f;
    public const float TorsoBottom = 186f;
    public static readonly Vector2 HeadCentre = new(70, 38);
    public static readonly Vector2 HeadRadius = new(16, 20);
    public static readonly Rect Neck = new(62, 50, 16, 21);

    public static readonly Vector2[] Torso = BuildTorso();
    public static readonly Zone[] TorsoOrder = [Zone.Chest, Zone.Stomach, Zone.Pelvis];

    public readonly record struct Segment(Vector2 A, Vector2 B, float Width);

    public static readonly Segment[] Arms =
    [
        new(new(40, 74), new(30, 130), 13), new(new(30, 130), new(27, 188), 10), new(new(27, 188), new(27, 196), 8),
        new(new(100, 74), new(110, 130), 13), new(new(110, 130), new(113, 188), 10), new(new(113, 188), new(113, 196), 8),
    ];

    public static readonly Segment[] Legs =
    [
        new(new(56, 184), new(52, 258), 18), new(new(52, 258), new(49, 332), 13), new(new(49, 336), new(39, 336), 8),
        new(new(84, 184), new(88, 258), 18), new(new(88, 258), new(91, 332), 13), new(new(91, 336), new(101, 336), 8),
    ];

    // Shoulders and hips are cubic curves, the sides straight lines (the reference SVG path).
    private static Vector2[] BuildTorso()
    {
        var points = new List<Vector2> { new(45, 66) };
        AddCubic(points, new(45, 66), new(54, 60), new(86, 60), new(95, 66));
        points.AddRange([new(97, 108), new(94, 150), new(92, 180)]);
        AddCubic(points, new(92, 180), new(83, 186), new(57, 186), new(48, 180));
        points.AddRange([new(46, 150), new(43, 108)]);
        return points.ToArray();
    }

    private static void AddCubic(List<Vector2> points, Vector2 p0, Vector2 c1, Vector2 c2, Vector2 p1, int segments = 24)
    {
        for (var i = 1; i <= segments; i++)
        {
            var t = i / (float)segments;
            var u = 1f - t;
            points.Add(u * u * u * p0 + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * p1);
        }
    }

    /// <summary>The part of the torso between two heights.</summary>
    public static Vector2[] Slice(float top, float bottom) => ClipY(ClipY(Torso, top, keepBelow: true), bottom, keepBelow: false);

    // Sutherland–Hodgman against one horizontal line.
    private static Vector2[] ClipY(Vector2[] input, float y, bool keepBelow)
    {
        var output = new List<Vector2>(input.Length + 2);
        bool Inside(Vector2 point) => keepBelow ? point.Y >= y : point.Y <= y;
        Vector2 Cross(Vector2 a, Vector2 b) => new(a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y), y);

        for (var i = 0; i < input.Length; i++)
        {
            var current = input[i];
            var next = input[(i + 1) % input.Length];
            if (Inside(current) && Inside(next)) output.Add(next);
            else if (Inside(current)) output.Add(Cross(current, next));
            else if (Inside(next)) { output.Add(Cross(current, next)); output.Add(next); }
        }
        return output.ToArray();
    }

    /// <summary>Leftmost and rightmost torso edge at height y.</summary>
    public static (float Min, float Max) XRangeAt(float y)
    {
        var (min, max) = (float.MaxValue, float.MinValue);
        for (var i = 0; i < Torso.Length; i++)
        {
            var a = Torso[i];
            var b = Torso[(i + 1) % Torso.Length];
            if ((a.Y - y) * (b.Y - y) > 0f || MathF.Abs(a.Y - b.Y) < 0.0001f) continue;
            var x = a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
            (min, max) = (MathF.Min(min, x), MathF.Max(max, x));
        }
        return min == float.MaxValue ? (0f, 0f) : (min, max);
    }

    public static bool OnAny(Vector2 point, Segment[] segments)
    {
        foreach (var s in segments)
            if (DistanceToSegment(point, s.A, s.B) <= s.Width * 0.5f) return true;
        return false;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared <= 0.0001f) return Vector2.Distance(point, a);
        var t = Math.Clamp(Vector2.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector2.Distance(point, a + ab * t);
    }

    public static bool InPolygon(Vector2 point, Vector2[] polygon)
    {
        var inside = false;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    public static bool InEllipse(Vector2 point, Vector2 centre, Vector2 radius)
    {
        var d = (point - centre) / radius;
        return d.LengthSquared() <= 1f;
    }
}
