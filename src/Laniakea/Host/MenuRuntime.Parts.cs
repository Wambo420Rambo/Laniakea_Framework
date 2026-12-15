using Laniakea.Rendering;

namespace Laniakea.Host;

// What the developer set in LaniakeaOptions for the menu frame and the overlay extras.
internal sealed partial class MenuRuntime
{
    // Without Laniakea UI's pages the developer's start values are the values (the Theme page would apply its own every frame).
    // The corner is set once in MenuSetup instead, so LaniakeaApp.NotificationCorner set before Run is kept.
    private void ApplyStartValues()
    {
        var notices = Context.Notices;
        notices.Enabled = _options.Notifications;
        notices.Seconds = _options.NotificationSeconds;
        _skin.Scale = _options.UiScale / 100f;
    }

    // Laniakea UI's own notices ("Fov on", "Undid …"), unless the app turned them off. Errors always show.
    private void Notice(string text, NoticeKind kind)
    {
        if (kind == NoticeKind.Error || _options.Has(MenuParts.Notices)) Notifications.Show(text, kind);
    }
}
