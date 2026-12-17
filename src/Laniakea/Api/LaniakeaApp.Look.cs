namespace Laniakea;

// Appearance and navigation settings that can change while the menu runs.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// General keyboard navigation, initially <see cref="LaniakeaOptions.KeyboardNavigation"/>
    /// (off by default). Read or set from any thread. The getter returns the requested
    /// value immediately; the menu applies it at the next frame boundary.
    /// Search, text entry, key capture, configured shortcuts and gamepad input are unchanged.
    /// With <c>Attach</c>, the host still owns its ImGui navigation flags and key events.
    /// This property is not saved by the framework.
    /// </summary>
    public bool KeyboardNavigation
    {
        get => Setup.Context.KeyboardNavigationRequested;
        set => Setup.Context.KeyboardNavigationRequested = value;
    }

    /// <summary>
    /// The translation of the text the menu draws: <see cref="LaniakeaOptions.Translate"/> until you set
    /// another one (or <c>null</c> for none). The menu draws the new language from the next frame, without
    /// a restart; earlier translations are forgotten. From any thread.
    /// <code>menu.Watch(s =&gt; s.Language, lang =&gt; menu.Translate = Lang.For(lang));</code>
    /// </summary>
    public Func<string, string?>? Translate
    {
        get => Setup.Context.Translate;
        set
        {
            void Apply() => Setup.Context.Translate = value;
            if (!_life.TryQueue(Apply)) Apply();
        }
    }

    /// <summary>
    /// Where notifications show: <see cref="LaniakeaOptions.NotificationCorner"/> until you set another
    /// corner, which shows from the next frame, without a restart. From any thread. With the Theme page it
    /// sets the page's own "Corner" choice, as if the user had picked it.
    /// </summary>
    public ScreenCorner NotificationCorner
    {
        get => Setup.Pages?.NotificationCorner ?? Setup.Context.Notices.Corner;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown notification corner.");
            void Apply()
            {
                if (Setup.Pages is { } pages) pages.NotificationCorner = value;
                else Setup.Context.Notices.Corner = value;
            }

            if (!_life.TryQueue(Apply)) Apply();
        }
    }
}
