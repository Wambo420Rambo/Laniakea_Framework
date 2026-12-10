using Laniakea.Customization.Astra.Controls;

namespace Laniakea.Customization.Astra;

/// <summary>
/// Astra's three pages, in the order the sidebar lists them. Loadout and Appearance
/// are classes of their own: [Page] on a member of a class type makes it a page.
/// </summary>
public sealed class AstraSettings(SaveStatus saveStatus)
{
    public AstraSettings() : this(new SaveStatus(null)) { }

    // Overview is two views: they read this object and save nothing themselves.
    [Page("Overview", Icon = Icon.User)]
    [Section("Equipped", Icon = Icon.Radar)]
    [LoadoutOrbit] public AstraSettings Orbit => this;

    [Section("Profile", Icon = Icon.User, Column = 1)]
    [OperatorCard] public AstraSettings Card => this;

    public string ActivePreset => Loadout.Preset.ToString();
    public string LastSaved => saveStatus.Text;

    /// <summary>Puts the Appearance page back to its defaults. The loadout stays.</summary>
    public void ResetAppearance() => Appearance.Reset();

    [Page("Loadout", Icon = Icon.Shield)]
    public Loadout Loadout = new();

    [Page("Appearance", Icon = Icon.Palette)]
    public Appearance Appearance = new();
}
