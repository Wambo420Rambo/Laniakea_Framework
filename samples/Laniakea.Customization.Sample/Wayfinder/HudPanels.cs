using System.Numerics;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// The Compass and Stamina panels. The user can drag them while the menu is open, and their
/// places are saved. They hide with the menu: set <c>ShowsWhenClosed</c> for a HUD that stays.
/// </summary>
public sealed class HudPanels
{
    private readonly Panel _compass;
    private readonly Panel _stamina;

    public HudPanels(PanelList panels, WorldSettings world)
    {
        _compass = panels.Add("Compass",
            ui => HudView.DrawCompass(ui.Painter, ui.Theme, ui.Next(HudView.Scaled(world, HudView.CompassHeight)), world),
            new Vector2(40, 120), new Vector2(250, 118));
        _stamina = panels.Add("Stamina",
            ui => HudView.DrawStamina(ui.Painter, ui.Theme, ui.Next(HudView.Scaled(world, HudView.StaminaHeight)), world),
            new Vector2(40, 260), new Vector2(250, 100));
        Follow(world);
    }

    /// <summary>Shows and hides the panels as the World &amp; HUD page says.</summary>
    public void Follow(WorldSettings world)
    {
        _compass.Visible = world.ShowCompass;
        _stamina.Visible = world.ShowStaminaBar;
    }
}
