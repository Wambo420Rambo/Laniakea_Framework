using System.Numerics;
using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// Makes the menu bigger or smaller without touching its layout code. The
/// menu is laid out and drawn at 100 %; while it draws, the mouse is moved
/// into those 100 % coordinates, and afterwards every vertex of the menu's
/// draw lists (window, popup, tooltip) is scaled around the window's top-left
/// corner. Fonts are baked at the scaled size (see <see cref="Fonts"/>), so
/// text stays sharp.
/// </summary>
internal static class UiScale
{
    /// <summary>One app's scale state (kept in its <see cref="Host.LaniakeaContext"/>).</summary>
    internal sealed class State
    {
        public readonly List<ImDrawListPtr> Lists = [];
        public Vector2 RealMouse;
        public Vector2 RealDelta;
        public float Value = 1f;
        public Vector2 Origin;
        public bool Active;
    }

    private static State S => Host.LaniakeaContext.Current.Scale;

    /// <summary>The scale in effect while the menu draws; 1 outside it.</summary>
    public static float Value => S.Value;

    public static Vector2 Origin => S.Origin;

    /// <summary>True between <see cref="Begin"/> and <see cref="End"/> with a scale other than 100 %.</summary>
    public static bool Active => S.Active;

    /// <summary>The real mouse movement this frame, in screen pixels.</summary>
    public static Vector2 RealMouseDelta => Active ? S.RealDelta : ImGui.GetIO().MouseDelta;

    internal static Vector2 RealMouse => Active ? S.RealMouse : ImGui.GetIO().MousePos;

    /// <param name="origin">The window's top-left corner, which stays put.</param>
    /// <param name="scale">The scale to draw at.</param>
    /// <param name="mouseScale">
    /// The scale to read the mouse at; normally the same. While the UI scale
    /// slider is dragged it stays at the scale the drag began with, so the
    /// slider's value follows the mouse instead of the size it causes.
    /// </param>
    public static void Begin(Vector2 origin, float scale, float? mouseScale = null)
    {
        S.Lists.Clear();
        S.Origin = origin;
        S.Value = scale;
        var input = mouseScale ?? scale;
        S.Active = MathF.Abs(scale - 1f) > 0.001f || MathF.Abs(input - 1f) > 0.001f;
        if (!Active) return;

        var io = ImGui.GetIO();
        S.RealMouse = io.MousePos;
        S.RealDelta = io.MouseDelta;
        if (IsValid(S.RealMouse)) io.MousePos = Origin + (S.RealMouse - Origin) / input;
        io.MouseDelta = S.RealDelta / input;
    }

    /// <summary>A draw list whose vertices <see cref="End"/> should scale. Call right after the window's Begin.</summary>
    public static unsafe void Track(ImDrawListPtr list)
    {
        if (!Active) return;
        foreach (var tracked in S.Lists)
            if (tracked.NativePtr == list.NativePtr) return;
        S.Lists.Add(list);
    }

    /// <summary>Scales what was drawn and gives the mouse back.</summary>
    public static unsafe void End()
    {
        if (!Active)
        {
            S.Value = 1f;
            return;
        }

        var io = ImGui.GetIO();
        io.MousePos = S.RealMouse;
        io.MouseDelta = S.RealDelta;

        foreach (var list in S.Lists)
        {
            var vertices = (ImDrawVert*)list.VtxBuffer.Data;
            for (var i = 0; i < list.VtxBuffer.Size; i++)
                vertices[i].pos = ToScreen(vertices[i].pos);

            var commands = (ImDrawCmd*)list.CmdBuffer.Data;
            for (var i = 0; i < list.CmdBuffer.Size; i++)
            {
                var clip = commands[i].ClipRect;
                var min = ToScreen(new Vector2(clip.X, clip.Y));
                var max = ToScreen(new Vector2(clip.Z, clip.W));
                commands[i].ClipRect = new Vector4(min.X, min.Y, max.X, max.Y);
            }
        }

        S.Lists.Clear();
        S.Active = false;
        S.Value = 1f;
    }

    public static Vector2 ToScreen(Vector2 layout) => Origin + (layout - Origin) * Value;

    public static Vector2 ToLayout(Vector2 screen) => Origin + (screen - Origin) / Value;

    /// <summary>
    /// The ImGui window rectangle for something laid out in <paramref name="layout"/>:
    /// big enough to hold both the layout and what it becomes on screen, so
    /// ImGui sees the real mouse over it and the layout's items fit inside.
    /// </summary>
    public static Rect Cover(Rect layout)
    {
        if (!Active) return layout;
        var min = Vector2.Min(layout.Min, ToScreen(layout.Min));
        var max = Vector2.Max(layout.Max, ToScreen(layout.Max));
        return new Rect(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    internal static Vector2 Rounded(Vector2 point) => new(MathF.Round(point.X), MathF.Round(point.Y));

    // Move only the geometry emitted by this call, after ImGui has finished
    // growing its buffer. Text, caret and selection stay together.
    internal static unsafe void Translate(ImDrawListPtr list, int first, Vector2 offset)
    {
        if (offset == Vector2.Zero) return;
        var buffer = list.VtxBuffer;
        var vertices = (ImDrawVert*)buffer.Data;
        for (var i = first; i < buffer.Size; i++) vertices[i].pos += offset;
    }

    /// <summary>A text position that lands on a whole screen pixel once scaled.</summary>
    public static Vector2 Snap(Vector2 layout)
    {
        return Active ? ToLayout(Rounded(ToScreen(layout))) : Rounded(layout);
    }

    private static bool IsValid(Vector2 mouse) => mouse.X > -1e30f && mouse.Y > -1e30f;
}
