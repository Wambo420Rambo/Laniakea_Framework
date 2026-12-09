using System.Numerics;
using static Laniakea.BodyShape;

namespace Laniakea;

/// <summary>
/// The mannequin for one set of offered zones, worked out once: which parts
/// are offered, and how the offered torso zones share the torso (36 / 34 / 30 %
/// with all three, equal shares otherwise). Drawing and hit tests read it every frame.
/// </summary>
internal sealed class BodyLayout
{
    private readonly bool[] _offered = new bool[Enum.GetValues<Zone>().Length];

    /// <summary>A horizontal slice of the torso that belongs to one zone, with its outline.</summary>
    public sealed record Band(Zone Zone, float Top, float Bottom, Vector2[] Shape, (float Min, float Max) TopEdge)
    {
        public float Centre => (Top + Bottom) * 0.5f;
    }

    public BodyLayout(IEnumerable<Zone> zones)
    {
        foreach (var zone in zones) _offered[(int)zone] = true;

        var torso = TorsoOrder.Where(Offers).ToArray();
        float[] weights = torso.Length == 3 ? [0.36f, 0.34f, 0.30f] : Enumerable.Repeat(1f / Math.Max(1, torso.Length), torso.Length).ToArray();
        Bands = new Band[torso.Length];
        var top = TorsoTop;
        for (var i = 0; i < torso.Length; i++)
        {
            var bottom = i == torso.Length - 1 ? TorsoBottom : top + (TorsoBottom - TorsoTop) * weights[i];
            Bands[i] = new Band(torso[i], top, bottom, Slice(top, bottom), XRangeAt(top));
            top = bottom;
        }
    }

    public Band[] Bands { get; }

    public bool Offers(Zone zone) => (int)zone >= 0 && (int)zone < _offered.Length && _offered[(int)zone];

    /// <summary>The zone under <paramref name="point"/> (model space), if it is offered.</summary>
    public Zone? HitTest(Vector2 point)
    {
        if (point.X < 0 || point.X > Width || point.Y < 0 || point.Y > Height) return null;

        if (Offers(Zone.Head) && InEllipse(point, HeadCentre, HeadRadius)) return Zone.Head;
        if (Offers(Zone.Neck) && Neck.Contains(point)) return Zone.Neck;

        if (InPolygon(point, Torso))
            foreach (var band in Bands)
                if (point.Y >= band.Top && point.Y <= band.Bottom) return band.Zone;

        if (Offers(Zone.Arms) && OnAny(point, Arms)) return Zone.Arms;
        if (Offers(Zone.Legs) && OnAny(point, Legs)) return Zone.Legs;
        return null;
    }
}
