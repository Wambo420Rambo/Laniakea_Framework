using Laniakea.Customization.Wayfinder.Controls;
using static Laniakea.Customization.Wayfinder.WayfinderSettings;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// The Controls page. A mod reads a key with <c>settings.Controls.OpenMap.IsActive</c>.
/// Laniakea UI doesn't stop a user from giving two actions the same key.
/// </summary>
public sealed class ControlSettings
{
    [Section("Keys", Icon = Icon.Bolt)]
    [Keycap(Description = ForYourMod)]                       public Bind OpenMap = new(Key.M, BindMode.Toggle);
    [Keycap(Label = "Toggle HUD", Description = ForYourMod)] public Bind ToggleHud = new(Key.H, BindMode.Toggle);
    [Keycap(Description = ForYourMod)]                       public Bind ShowObjective = new(Key.J, BindMode.Hold);

    [Section("Movement and camera", Icon = Icon.Move)]
    [WayfinderToggle(Description = ForYourMod)]                            public bool HoldToSprint = true;
    [WayfinderToggle(Label = "Invert camera Y", Description = ForYourMod)] public bool InvertCameraY;
    [WayfinderSlider(1, 10, Description = ForYourMod)]                        public int MouseSensitivity = 5;

    [Section("Your keys", Icon = Icon.Eye, Column = 1)]
    [KeyMap] public ControlSettings Map => this;
}
