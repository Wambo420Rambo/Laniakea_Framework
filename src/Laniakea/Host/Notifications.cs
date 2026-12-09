using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Host;

/// <summary>
/// Short messages in a corner of the screen ("Config saved"). <see cref="Show"/>
/// works from any thread; the host draws them every frame, menu open or not.
/// Each stays <see cref="Seconds"/>; the newest is nearest the corner.
/// The Theme page sets the corner, the time and the size.
/// </summary>
internal static class Notifications
{
    private const long FadeMilliseconds = 250;
    private const int MaxShown = 4;
    private const float Width = 300f;
    private const float Height = 40f;
    private const float Margin = 18f;

    /// <summary>One app's notifications and their settings (kept in its <see cref="LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public readonly object Gate = new();
        public readonly List<(string Text, NoticeKind Kind, long At)> Items = [];
        public volatile bool Enabled = true;
        public ScreenCorner Corner = ScreenCorner.BottomRight;
        public float Seconds = 3.5f;
        public float Scale = 1f;
    }

    private static State S => LaniakeaContext.Current.Notices;

    /// <summary>Off: only errors are shown (the Theme page's "Notifications" toggle).</summary>
    public static bool Enabled { get => S.Enabled; set => S.Enabled = value; }

    public static ScreenCorner Corner { get => S.Corner; set => S.Corner = value; }

    /// <summary>How long each message stays.</summary>
    public static float Seconds { get => S.Seconds; set => S.Seconds = value; }

    /// <summary>Size, 1 = 100 %.</summary>
    public static float Scale { get => S.Scale; set => S.Scale = value; }

    private static long LifeMilliseconds => (long)(Seconds * 1000f);

    public static void Show(string text, NoticeKind kind = NoticeKind.Info) => Show(S, text, kind);

    /// <summary>Shows a message in <paramref name="state"/>'s app, from any thread.</summary>
    public static void Show(State state, string text, NoticeKind kind = NoticeKind.Info)
    {
        var (Gate, Items, Enabled) = (state.Gate, state.Items, state.Enabled);
        if (string.IsNullOrWhiteSpace(text) || (!Enabled && kind != NoticeKind.Error)) return;
        lock (Gate)
        {
            Items.Add((text.Trim(), kind, Environment.TickCount64));
            if (Items.Count > MaxShown) Items.RemoveRange(0, Items.Count - MaxShown);
        }
    }

    /// <summary>For tests.</summary>
    internal static IReadOnlyList<string> Current
    {
        get { lock (S.Gate) return S.Items.Select(i => i.Text).ToList(); }
    }

    internal static void Clear()
    {
        lock (S.Gate) S.Items.Clear();
    }

    /// <summary>Where the stack starts with no panel position: the corner from the Theme page.</summary>
    public static Vector2 CornerAnchor(Vector2 display)
    {
        var corner = S.Corner;
        var right = corner is ScreenCorner.TopRight or ScreenCorner.BottomRight or ScreenCorner.Custom; // Custom starts bottom-right until dragged
        var bottom = corner is ScreenCorner.BottomLeft or ScreenCorner.BottomRight or ScreenCorner.Custom;
        return new Vector2(right ? display.X - Margin : Margin, bottom ? display.Y - Margin : Margin);
    }

    /// <summary>The empty box shown while the menu is open, so the user can drag where notices appear.</summary>
    public static Rect Placeholder(Vector2 anchor, Vector2 display)
    {
        var right = anchor.X > display.X * 0.5f;
        var bottom = anchor.Y > display.Y * 0.5f;
        return new Rect(right ? anchor.X - Width : anchor.X, bottom ? anchor.Y - Height : anchor.Y, Width, Height);
    }

    /// <summary>Draws the stack from the corner, or from <paramref name="anchor"/> (a dragged panel) growing away from the nearest screen edges.</summary>
    public static void Draw(Painter painter, Theme t, Vector2 display, Vector2? anchor = null)
    {
        var state = S;
        var (Gate, Items, Corner, Scale) = (state.Gate, state.Items, state.Corner, state.Scale);
        (string Text, NoticeKind Kind, long At)[] items;
        var now = Environment.TickCount64;
        var lifetime = LifeMilliseconds;
        lock (Gate)
        {
            if (Items.Count == 0) return; // nothing to show: no work and no garbage
            for (var i = Items.Count - 1; i >= 0; i--)
                if (now - Items[i].At > lifetime) Items.RemoveAt(i);
            items = Items.ToArray();
        }

        // Laid out at 100 % from the corner, then scaled around it.
        var start = anchor ?? CornerAnchor(display);
        var right = anchor is { } a ? a.X > display.X * 0.5f : Corner is ScreenCorner.TopRight or ScreenCorner.BottomRight;
        var bottom = anchor is { } b ? b.Y > display.Y * 0.5f : Corner is ScreenCorner.BottomLeft or ScreenCorner.BottomRight;
        var first = painter.VertexCount;
        var life = LifeMilliseconds;

        var y = start.Y;
        for (var i = items.Length - 1; i >= 0; i--)
        {
            var (text, kind, at) = items[i];
            var age = now - at;
            var fade = MathF.Min(1f, MathF.Min(age, life - age) / (float)FadeMilliseconds);
            var slide = (1f - MathF.Min(1f, age / (float)FadeMilliseconds)) * 24f * (right ? 1f : -1f); // in from the screen edge
            var width = MathF.Min(MathF.Max(Width, Painter.Measure(TextStyle.Body, text).X + 40f), display.X * 0.4f / Scale);
            var x = right ? start.X - width : start.X;
            var box = new Rect(MathF.Round(x + slide), MathF.Round(bottom ? y - Height : y), width, Height);
            var p = painter.Faded(fade);

            var colour = kind switch { NoticeKind.Success => t.Mint, NoticeKind.Error => t.Danger, _ => t.Accent };
            p.Fill(box, t.Popup with { W = 1f }, t.CardRadius);
            p.Border(box, t.Line2, t.CardRadius);
            p.Fill(new Rect(box.X + 10f, box.Center.Y - 9f, 3f, 18f), colour, 1.5f);
            p.Text(TextStyle.Body, new Rect(box.X + 22f, box.Y, box.W - 32f, box.H), text, t.Ink);
            y = bottom ? box.Y - 8f : box.Bottom + 8f;
        }

        painter.ScaleSince(first, start, Scale);
    }
}
