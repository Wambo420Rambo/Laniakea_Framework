using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// A <see cref="Bind"/>: the keybind chip (click, then press a key) and a
/// mode button beside it that steps through Hold, Toggle, Always and Off.
/// A dot on the mode button lights up while the bind is active.
/// </summary>
internal sealed class BindControl : Control<Bind>, Lists.IReservesKeys
{
    private const float ModeWidth = 64f;
    private const float Gap = 6f;

    private readonly KeybindControl _key = new();
    private Key _menu, _panic;

    /// <summary>The menu and panic keys, which the chip never takes and a loaded bind loses.</summary>
    public void Reserve(Key menu, Key panic) => (_menu, _panic) = (menu, panic);

    /// <summary>A bind loaded with the menu or panic key (from a file, Set or a config code) gets no key.</summary>
    public override void Sanitize(ref Bind value)
    {
        if (value is { Key: var key } && key != Key.None && (key == _menu || key == _panic))
            value = new Bind(Key.None, value.Mode);
    }

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref Bind value)
    {
        value ??= new Bind();
        var bounds = context.Bounds;
        var keyArea = new Rect(bounds.X, bounds.Y, bounds.W - ModeWidth - Gap, bounds.H);
        var modeArea = new Rect(bounds.Right - ModeWidth, bounds.Y, ModeWidth, bounds.H);

        var key = value.Key;
        _key.Draw(context.Within(keyArea), ref key);
        if (key != value.Key)
        {
            value.Key = key;
            context.Changed();
        }

        if (context.Clicked(modeArea, out var hovered, ".mode"))
        {
            value.Mode = Next(value.Mode);
            context.Changed();
        }

        DrawMode(context, modeArea, value, hovered);
        if (hovered)
            Tooltip.Show("Hold: on while the key is down.\nToggle: each press switches it.\nAlways: always on.\nOff: never on.");
    }

    private static void DrawMode(ControlContext context, Rect area, Bind bind, bool hovered)
    {
        var theme = context.Theme;
        var p = context.Painter;
        p.Fill(area, theme.Hover, theme.FrameRadius);
        p.Border(area, hovered ? theme.AccentLine : theme.Line, theme.FrameRadius);

        var active = bind.Mode is BindMode.Always || (bind.Mode is BindMode.Toggle && bind.IsActive);
        var dot = new System.Numerics.Vector2(area.X + 10f, area.Center.Y);
        p.CircleFill(dot, 3f, active ? theme.Accent : theme.Ink3);
        p.Text(TextStyle.Caption, area with { X = area.X + 16f, W = area.W - 16f }, EnumText<BindMode>.Of(bind.Mode), theme.Ink2, Align.Center);
    }

    private static BindMode Next(BindMode mode) => mode switch
    {
        BindMode.Hold => BindMode.Toggle,
        BindMode.Toggle => BindMode.Always,
        BindMode.Always => BindMode.Off,
        _ => BindMode.Hold,
    };
}
