namespace Laniakea;

// The theme, changed while the menu runs.
public sealed partial class LaniakeaApp<TSettings>
{
    private volatile Theme _theme;

    /// <summary>
    /// The app's own theme: <see cref="LaniakeaOptions.Theme"/> until you set another one, which the menu
    /// shows from the next frame. From any thread. With the Theme page it is the "Default" entry: a user who
    /// picked another theme or accent keeps it. The accent follows the app theme until the user picks one;
    /// the Theme page then saves the accent that is showing.
    /// <code>menu.Watch(s =&gt; s.Accent, colour =&gt; menu.Theme = MyTheme.WithAccent(colour));</code>
    /// </summary>
    public Theme Theme
    {
        get => _theme;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == _theme) return;
            _theme = value;
            void Apply()
            {
                if (Setup.Pages is { } pages) pages.SetApp(value);
                else Setup.Skin.Theme = value;
            }

            if (!_life.TryQueue(Apply)) Apply();
        }
    }
}
