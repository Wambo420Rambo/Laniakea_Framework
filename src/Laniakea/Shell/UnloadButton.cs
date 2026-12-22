using System.Numerics;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>
/// Sidebar button that closes the whole app. The first click arms it for
/// three seconds ("Confirm exit"); a second click after 300 ms while armed closes.
/// </summary>
internal sealed class UnloadButton(Skin skin, Key panicKey)
{
    private string? _closeTip;

    private Theme t => skin.Theme;

    private const long ArmMilliseconds = 3000;
    private const long ConfirmDelayMilliseconds = 300;
    private long _armedUntil;

    public bool Armed => _armedUntil != 0;

    public void Disarm() => _armedUntil = 0;

    // An early double click is ignored, without shortening or extending the
    // original confirmation window. Use the same clock for expiry and clicks.
    internal bool Click(long now)
    {
        Expire(now);
        if (!Armed)
        {
            _armedUntil = now + ArmMilliseconds;
            return false;
        }

        return now >= _armedUntil - ArmMilliseconds + ConfirmDelayMilliseconds;
    }

    private void Expire(long now)
    {
        if (Armed && now > _armedUntil) Disarm();
    }

    /// <summary>
    /// Draws the button with a divider above it. Returns true when the user
    /// confirmed. <paramref name="blocked"/>: a popup is open, ignore the mouse.
    /// </summary>
    public bool Draw(Painter p, Rect area, bool blocked)
    {
        var now = Environment.TickCount64;
        Expire(now);

        p.Divider(area.Min, new Vector2(area.Right, area.Y), t.Line);
        var button = new Rect(area.X, area.Y + (area.H - t.ButtonHeight), area.W, t.ButtonHeight);

        var confirmed = false;
        var hovered = false;
        if (!blocked && Interact.Released("##unload", button, button, out hovered))
            confirmed = Click(now);

        if (hovered)
        {
            Interact.HandCursor();
            Tooltip.Show(Armed
                ? "Click again to exit the app"
                : _closeTip ??= (panicKey == Key.None ? "Exit the app" : $"Exit the app ({KeyNames.Display(panicKey)})"));
        }

        var fill = Armed ? Painter.WithAlpha(t.Danger, 0.16f)
            : hovered ? Painter.WithAlpha(t.Danger, 0.08f)
            : Vector4.Zero;
        var border = Armed ? Painter.WithAlpha(t.Danger, 0.60f)
            : hovered ? Painter.WithAlpha(t.Danger, 0.35f)
            : t.Line;
        p.Fill(button, fill, t.FrameRadius);
        p.Border(button, border, t.FrameRadius);

        var iconTop = button.Y + (button.H - t.SmallIconSize) * 0.5f;
        var iconBox = new Rect(button.X + t.ItemInset, iconTop, t.SmallIconSize, t.SmallIconSize);
        p.Icon(Icon.Power, iconBox, Armed || hovered ? t.Danger : t.Ink2);

        var textX = iconBox.Right + t.ItemInset;
        var textColour = Armed ? t.Danger : hovered ? t.Ink : t.Ink2;
        p.Text(TextStyle.Caption, new Rect(textX, button.Y, button.Right - textX, button.H),
            Armed ? "Confirm exit" : "Exit app", textColour);

        if (!Armed && panicKey != Key.None)
            DrawKeyBadge(p, button, KeyNames.Short(panicKey));

        return confirmed;
    }

    private void DrawKeyBadge(Painter p, Rect button, string text)
    {
        var width = MathF.Max(32f, MathF.Round(Painter.Measure(TextStyle.Caption, text).X) + t.ItemInset);
        var pad = (button.H - t.BadgeHeight) * 0.5f;
        var badge = new Rect(button.Right - t.ItemInset - width, button.Y + pad, width, t.BadgeHeight);
        p.Fill(badge, t.Hover, t.BadgeRadius);
        p.Border(badge, t.Line2, t.BadgeRadius);
        p.Text(TextStyle.Caption, badge, text, t.Ink2, Align.Center);
    }
}
