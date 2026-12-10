using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>Wayfinder's key setting: <c>[Keycap] public Bind OpenMap = new(Key.M, BindMode.Toggle)</c>.</summary>
public sealed class KeycapAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<KeycapControl>(line, file);

/// <summary>
/// Click the key, then press another one. Esc keeps the old key, Backspace clears it.
/// The word beside it steps through the ways the key can work (Hold, Toggle, Always, Off).
/// </summary>
public sealed class KeycapControl : Control<Bind>
{
    private const float ModeWidth = 76f;

    private static readonly Key[] AllKeys = [.. Enum.GetValues<Key>().Where(key => key != Key.None)];
    private static readonly BindMode[] Modes = Enum.GetValues<BindMode>();
    private static readonly string[] ModeNames = [.. Modes.Select(mode => mode.ToString())];

    private bool _ready; // every key was up once since the click, so the click itself isn't taken for the new key

    public override void Draw(ControlContext context, ref Bind value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        if (context.CapturingKeys) Capture(context, value);

        var waiting = context.CapturingKeys;
        var text = waiting ? "Press a key" : Keys.Name(value.Key);
        var width = MathF.Max(38f, Painter.Measure(TextStyle.Body, text).X + 24f);
        var cap = new Rect(bounds.Right - width, bounds.Y, width, bounds.H - 2f);
        if (context.Clicked(cap, out var hovered) && !waiting)
        {
            context.StartKeyCapture();
            _ready = false;
        }
        DrawCap(painter, theme, cap, text, waiting, hovered);

        var mode = new Rect(cap.X - ModeWidth - 12f, bounds.Y, ModeWidth, bounds.H);
        if (context.Clicked(mode, out var overMode, part: "mode"))
        {
            value.Mode = Modes[(Array.IndexOf(Modes, value.Mode) + 1) % Modes.Length];
            context.Changed(); // the Bind was changed in place, which only its control can know
        }
        painter.Text(TextStyle.Caption, mode, ModeNames[Array.IndexOf(Modes, value.Mode)], overMode ? theme.Accent2 : theme.Ink2, Align.Right);
    }

    /// <summary>One key, seen from slightly above.</summary>
    public static void DrawCap(Painter painter, Theme theme, Rect cap, string text, bool lit, bool hovered = false)
    {
        if (lit) Neon.Glow(painter, cap, theme.Accent, 5f, 0.9f, 5);
        painter.Fill(cap with { Y = cap.Y + 4f }, lit ? Painter.WithAlpha(theme.Accent, 0.45f) : theme.Surface2, 5f);
        painter.Fill(cap with { H = cap.H - 1f }, lit ? theme.Accent : theme.Surface3, 5f);
        painter.Border(cap with { H = cap.H - 1f }, lit ? theme.Accent2 : hovered ? theme.Accent : theme.Line2, 5f);
        painter.Text(TextStyle.Body, cap with { H = cap.H - 2f }, text, lit ? theme.Base : theme.Ink, Align.Center);
    }

    private void Capture(ControlContext context, Bind bind)
    {
        context.StartKeyCapture(); // said again every frame: a capture nobody renews ends by itself
        var pressed = Key.None;
        foreach (var key in AllKeys)
            if (context.IsKeyDown(key)) { pressed = key; break; }

        if (pressed == Key.None) _ready = true;
        if (!_ready || pressed == Key.None || context.IsReserved(pressed)) return;

        if (pressed != Key.Escape)
        {
            bind.Key = pressed == Key.Backspace ? Key.None : pressed;
            context.Changed();
        }
        context.StopKeyCapture();
    }
}
