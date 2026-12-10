using Laniakea.Customization.Wayfinder.Controls;
using static Laniakea.Customization.Wayfinder.WayfinderSettings;

namespace Laniakea.Customization.Wayfinder;

/// <summary>The Gameplay page. Attributes are enough here: every row is one value, drawn by one of Wayfinder's controls.</summary>
public sealed class GameplaySettings
{
    [Section("Interaction", Icon = Icon.Aim)]
    [WayfinderSlider(1, 5, Suffix = " m", Description = ForYourMod)] public int InteractionRange = 3;
    [WayfinderToggle(Description = ForYourMod)]                   public bool HoldInteraction = true;
    [WayfinderToggle(Description = ForYourMod)]                   public bool InteractionHints = true;

    // EnableIf on the section locks every row except the switch itself.
    [Section("Auto-pickup", Icon = Icon.Layers, EnableIf = nameof(EnableAutoPickup))]
    [WayfinderToggle(Label = "Enable auto-pickup", Description = ForYourMod)] public bool EnableAutoPickup;
    [WayfinderToggle(Description = ForYourMod)]                               public bool CommonMaterials = true;
    [WayfinderToggle(Description = ForYourMod)]                               public bool RareMaterials;
    [WayfinderToggle(Description = ForYourMod)]                               public bool QuestItems = true;

    [Section("Camera", Icon = Icon.Eye, Column = 1)]
    [WayfinderSlider(2, 8, Suffix = " m", Description = ForYourMod)] public int CameraDistance = 5;

    // "!" turns the condition around: locked while Reduce camera shake is on.
    [WayfinderSlider(0, 100, Suffix = "%", EnableIf = "!" + nameof(ReduceCameraShake), Description = ForYourMod)]
    public int CameraShake = 35;

    [WayfinderToggle(Description = "Sample setting: while it is on, a real mod would ignore Camera shake.")]
    public bool ReduceCameraShake;

    // A picture of the values above. Its "value" is this whole object, so it has none of its own.
    [Section("Live preview", Icon = Icon.Monitor, Column = 1)]
    [LivePreview] public GameplaySettings Preview => this;

    /// <summary>
    /// The Overview page's shortcut. Not a setting of its own: it is on when the two switches
    /// above let common materials through, so the two pages can never disagree.
    /// </summary>
    public bool PicksUpCommonMaterials
    {
        get => EnableAutoPickup && CommonMaterials;
        set
        {
            CommonMaterials = value;
            if (value) EnableAutoPickup = true;
        }
    }
}
