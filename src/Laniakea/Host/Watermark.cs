using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Host;

/// <summary>The small bar in the top-left corner of the screen: app name, FPS and the time.</summary>
internal static class Watermark
{
    private const float Margin = 14f;
    private const float Height = 30f;
    private const float Padding = 12f;

    /// <summary>Default top-left corner.</summary>
    public static readonly Vector2 Home = new(Margin, Margin);

    /// <summary>Draws the bar with its top-left at <paramref name="origin"/> (default <see cref="Home"/>); returns where it went.</summary>
    /// <param name="scale">Size, 1 = 100 % (the Theme page's Watermark size).</param>
    /// <param name="times">Adds Laniakea UI's and OnDraw's time per frame when given (the Theme page's Frame times).</param>
    public static Rect Draw(Painter p, Theme t, string title, float scale = 1f, TextCache<(int, int, int, int)>? details = null, FrameTimer? times = null,
        Vector2? origin = null)
    {
        var at = origin ?? Home;
        var first = p.VertexCount;
        var now = DateTime.Now;
        var key = ((int)MathF.Round(ImGui.GetIO().Framerate), now.Hour * 60 + now.Minute, times?.Laniakea ?? -1, times?.Draw ?? -1);
        var text = details?.Get(key) ?? Details(key);
        var titleWidth = Painter.MeasureForScaling(TextStyle.Body, scale, title).X;
        var detailsWidth = Painter.MeasureForScaling(TextStyle.Caption, scale, text).X;
        var box = new Rect(at.X, at.Y, Padding + 10f + titleWidth + Padding + 1f + Padding + detailsWidth + Padding, Height);

        p.Fill(box, t.Popup with { W = 0.92f }, t.FrameRadius);
        p.Border(box, t.Line2, t.FrameRadius);
        p.Fill(new Rect(box.X, box.Y, box.W, 2f), t.Accent, t.FrameRadius, Corners.Top);

        var mark = new Vector2(box.X + Padding + 3f, box.Center.Y + 1f);
        p.Diamond(mark, 4f, t.Accent2);
        var x = box.X + Padding + 10f;
        p.TextForScaling(TextStyle.Body, scale, new Rect(x, box.Y + 1f, titleWidth, box.H), title, t.Ink);
        x += titleWidth + Padding;
        p.Line(new Vector2(x, box.Y + 8f), new Vector2(x, box.Bottom - 7f), t.Line2);
        p.TextForScaling(TextStyle.Caption, scale, new Rect(x + Padding, box.Y + 1f, detailsWidth, box.H), text, t.Ink2);
        p.ScaleSince(first, at, scale);
        return new Rect(at.X, at.Y, box.W * scale, box.H * scale);
    }

    /// <summary>
    /// "144 fps   21:07", or with frame times "144 fps   menu 0.12 ms   draw 0.40 ms   21:07"
    /// (times in hundredths of a millisecond, -1 for none).
    /// </summary>
    public static string Details((int Fps, int Minute, int Laniakea, int Draw) key) => key.Laniakea < 0
        ? $"{key.Fps} fps   {key.Minute / 60:00}:{key.Minute % 60:00}"
        : $"{key.Fps} fps   menu {key.Laniakea / 100}.{key.Laniakea % 100:00} ms   draw {key.Draw / 100}.{key.Draw % 100:00} ms   {key.Minute / 60:00}:{key.Minute % 60:00}";
}
