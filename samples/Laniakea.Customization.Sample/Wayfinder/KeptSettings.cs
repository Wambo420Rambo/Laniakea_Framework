namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// Apply and Cancel. Every change works (and is saved) at once, so there is nothing to apply in the
/// usual sense: this remembers the settings the user last agreed to, and can bring them back.
/// </summary>
public sealed class KeptSettings
{
    private readonly LaniakeaApp<WayfinderSettings> _menu;
    private string _kept;

    public KeptSettings(LaniakeaApp<WayfinderSettings> menu)
    {
        _menu = menu;
        _kept = Code();
        menu.Loaded += Keep; // the settings file has been read: start from its values
        menu.Changed += _ => Differs = Code() != _kept;
    }

    /// <summary>Something was changed since <see cref="Keep"/>.</summary>
    public bool Differs { get; private set; }

    public void Keep()
    {
        _kept = Code();
        Differs = false;
    }

    public void BringBack()
    {
        _menu.Config.FromCode(_kept);
        Differs = false;
    }

    // All settings as one text, the same one the Configs page exports.
    private string Code() => _menu.Config.ToCode(includeKeys: true);
}
