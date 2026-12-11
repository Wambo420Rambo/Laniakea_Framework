using ImGuiNET;

namespace Laniakea.Rendering;

/// <summary>
/// Smooth values for your own controls, remembered by id between frames:
/// a hover glow that fades in and out, a knob that slides, a panel that opens.
/// Frame-rate independent. Use on the menu's thread.
/// <code>var glow = Anim.Toward(context.Id + ".hover", hovered ? 1f : 0f);
/// painter.Fill(rect, Painter.WithAlpha(theme.Accent, 0.2f * glow));</code>
/// </summary>
public static class Anim
{
    /// <summary>How fast values move when the theme doesn't say: about 95 % of the way in a fifth of a second.</summary>
    public const float DefaultSpeed = 15f;

    // Dynamic ids (list items, panels) are capped so a long session can't grow this forever.
    private const int MaxAnimations = 8192;

    /// <summary>
    /// Moves the value for <paramref name="id"/> toward <paramref name="target"/>
    /// and returns it. The first call returns <paramref name="target"/> (nothing
    /// animates in on the first frame). A higher <paramref name="speed"/> is
    /// snappier; 0 uses the theme's <see cref="Theme.AnimationSpeed"/>.
    /// </summary>
    public static float Toward(string id, float target, float speed = 0f) =>
        Toward(Host.LaniakeaContext.Current, id, target, speed);

    // The same, on an app given explicitly (a control's own app, F11).
    internal static float Toward(Host.LaniakeaContext app, string id, float target, float speed = 0f)
    {
        if (speed <= 0f) speed = app.AnimationSpeed;
        var values = app.Animations;
        if (!values.TryGetValue(id, out var value))
        {
            if (values.Count >= MaxAnimations) values.Clear();
            values[id] = target;
            return target;
        }

        var step = 1f - MathF.Exp(-speed * MathF.Max(0f, ImGui.GetIO().DeltaTime));
        value += (target - value) * step;
        if (MathF.Abs(target - value) < 0.001f) value = target;
        values[id] = value;
        return value;
    }

    /// <summary>0 to 1: how far the hover fade for <paramref name="context"/>'s control (or its <paramref name="part"/>) has come.</summary>
    public static float Hover(ControlContext context, bool hovered, string part = "") =>
        Toward(context.App, context.App.Id(context.Id, part.Length == 0 ? ".hover" : part + ".hover"), hovered ? 1f : 0f);

    /// <summary>0 to 1: the fade for a control that is pressed (or on): eases toward 1 while <paramref name="on"/>.</summary>
    public static float On(ControlContext context, bool on, string part = "") =>
        Toward(context.App, context.App.Id(context.Id, part.Length == 0 ? ".on" : part + ".on"), on ? 1f : 0f);
}
