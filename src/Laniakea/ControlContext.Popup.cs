using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea;

// The popup placement: on screen, above the control when it would run off the bottom.
public readonly partial struct ControlContext
{
    /// <summary>
    /// Draws this control's popup in <paramref name="area"/>, on top of the
    /// whole menu. Call it every frame while <see cref="PopupOpen"/>, inside a
    /// <c>using</c>, and lay the content out from <see cref="PopupContext.Bounds"/>.
    /// A click outside the popup or Esc closes it.
    /// <code>
    /// if (context.PopupOpen)
    /// {
    ///     using var popup = context.Popup(area);
    ///     if (popup.Clicked(option, out var hovered, "0")) { value = 0; popup.Close(); }
    /// }
    /// </code>
    /// </summary>
    public PopupContext Popup(Rect area)
    {
        _interaction.MarkPopupDrawn();

        // A popup that would run off the bottom of the screen opens above the control instead.
        var display = UiScale.ToLayout(ImGui.GetIO().DisplaySize);
        const float margin = 8f;
        if (area.Bottom > display.Y - margin && area.Y >= Bounds.Bottom)
        {
            var gap = area.Y - Bounds.Bottom;
            area = area with { Y = MathF.Max(margin, Bounds.Y - gap - area.H) };
        }

        // Keep the whole popup on screen: a long list is capped and scrolls inside.
        var width = MathF.Min(area.W, MathF.Max(0f, display.X - margin * 2f));
        var height = MathF.Min(area.H, MathF.Max(0f, display.Y - margin * 2f));
        var x = Math.Clamp(area.X, margin, MathF.Max(margin, display.X - width - margin));
        var y = Math.Clamp(area.Y, margin, MathF.Max(margin, display.Y - height - margin));
        return new PopupContext(Theme, new Rect(x, y, width, height), Join(".popup"), _interaction);
    }
}
