using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="ButtonAttribute"/> and calls the method on click.</summary>
internal sealed class ButtonControl(string text, bool besideLabel, bool confirm, ButtonStyle style = ButtonStyle.Auto) : UnboundControl
{
    private const long ArmMilliseconds = 3000;
    private long _armedUntil;

    public override bool Wide => !besideLabel;

    internal override void Draw(ControlContext context, MemberBinding? member)
    {
        var caption = text.Length > 0 ? text : Labels.FromName(member?.Name ?? "Run");
        var now = Environment.TickCount64;
        if (_armedUntil != 0 && now > _armedUntil) _armedUntil = 0;
        var armed = _armedUntil != 0;

        var bounds = context.Bounds;
        var area = new Rect(bounds.X, bounds.Y + 1f, bounds.W, bounds.H - 2f);
        var kind = armed ? ButtonStyle.Danger : style != ButtonStyle.Auto ? style : besideLabel ? ButtonStyle.Plain : ButtonStyle.Accent;
        if (!ButtonView.Draw(context, area, armed ? "Click again" : caption, "", kind, onRelease: confirm || kind == ButtonStyle.Danger)) return;

        if (confirm && !armed)
        {
            _armedUntil = now + ArmMilliseconds;
            return;
        }

        _armedUntil = 0;
        Run(caption, member, context.App, context.IsBuiltInRow);
        context.Changed(); // an action may change settings; save them
    }

    // ButtonPressed first: a handler can mark the press handled and skip the method.
    internal static void Run(string caption, MemberBinding? member, LaniakeaContext? app = null, bool builtIn = false)
    {
        app ??= LaniakeaContext.Current;
        try
        {
            if (app.ButtonPressed is { } pressed)
            {
                var press = new ButtonPress(member?.Name ?? caption, caption, !builtIn);
                pressed(press);
                if (press.Handled) return;
            }

            member?.Invoke();
        }
        catch (Exception error)
        {
            Faults.Report(app.Faults, caption, error); // logged with its stack trace, shown, and the menu carries on
        }
    }
}
