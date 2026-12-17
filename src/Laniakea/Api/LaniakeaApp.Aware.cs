using Laniakea.Host;
using Laniakea.Model;

namespace Laniakea;

// ILaniakeaApp: settings that implement ILaniakeaAware get the app; button presses are reported.
public sealed partial class LaniakeaApp<TSettings> : ILaniakeaApp
{
    private bool _attached;

    /// <summary>
    /// Raised on the menu's thread when a <c>[Button]</c> is clicked (or its
    /// hotkey pressed), before its method runs. Set <see cref="ButtonPress.Handled"/>
    /// to skip the method.
    /// <code>menu.ButtonPressed += press =&gt; Log(press.Name);</code>
    /// </summary>
    public event Action<ButtonPress>? ButtonPressed;

    // Once, at the start of the first frame: every ILaniakeaAware settings object gets the app.
    private void AttachAware()
    {
        if (_attached) return;
        _attached = true;
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (Settings is ILaniakeaAware aware && seen.Add(Settings)) aware.Attached(this);
        foreach (var row in Setup.Model.AllRows)
            if (row.Member?.Target is ILaniakeaAware nested && seen.Add(nested))
                nested.Attached(this);
    }

    private void RaiseButton(ButtonPress press)
    {
        if (!RaiseEach("ButtonPressed handler", ButtonPressed, press)) press.Handled = true;
    }

    private void WireAware(MenuRuntime runtime)
    {
        runtime.FrameStarted += AttachAware;
        runtime.Context.ButtonPressed = RaiseButton;
    }
}
