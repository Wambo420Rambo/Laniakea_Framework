using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

// Pictures and icons.
public readonly partial struct Painter
{
    /// <summary>
    /// Draws a GPU texture into <paramref name="r"/>, cropped to fill it
    /// (the middle of a picture of another shape is kept), with rounded corners.
    /// </summary>
    public void Image(Rect r, IntPtr texture, Vector2 textureSize, float radius = 0f, float opacity = 1f, Corners corners = Corners.All)
    {
        var target = r.W / MathF.Max(1f, r.H);
        var source = textureSize.X / MathF.Max(1f, textureSize.Y);
        var uvMin = Vector2.Zero;
        var uvMax = Vector2.One;
        if (source > target)
        {
            var keep = target / source;
            uvMin.X = (1f - keep) * 0.5f;
            uvMax.X = 1f - uvMin.X;
        }
        else if (source < target)
        {
            var keep = source / target;
            uvMin.Y = (1f - keep) * 0.5f;
            uvMax.Y = 1f - uvMin.Y;
        }

        _list.AddImageRounded(texture, r.Min, r.Max, uvMin, uvMax, C(new Vector4(1f, 1f, 1f, opacity)), radius, ToImGui(corners));
    }

    // ── Icons ───────────────────────────────────────────────────────────

    /// <summary>Draws one of Laniakea UI's icons in <paramref name="box"/>.</summary>
    public void Icon(Icon icon, Rect box, Vector4 colour) => Icons.Draw(this, icon, box, colour);

    /// <summary>
    /// Draws a <see cref="CustomIcons"/> icon in <paramref name="box"/>, tinted
    /// <paramref name="colour"/>. False (and nothing drawn) when there is no
    /// icon by that name or its picture hasn't loaded yet.
    /// </summary>
    public bool Icon(string name, Rect box, Vector4 colour)
    {
        if (CustomIcons.PathOf(name) is not { } path || !Pictures.TryGet(path, out var texture, out _)) return false;
        _list.AddImage(texture, box.Min, box.Max, Vector2.Zero, Vector2.One, C(colour));
        return true;
    }

    /// <summary>The custom icon <paramref name="name"/> when there is one, else <paramref name="icon"/>.</summary>
    internal void Icon(Icon icon, string? name, Rect box, Vector4 colour)
    {
        if (name is null || !Icon(name, box, colour)) Icon(icon, box, colour);
    }
}
