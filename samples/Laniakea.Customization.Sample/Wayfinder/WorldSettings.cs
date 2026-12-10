using Laniakea.Customization.Wayfinder.Controls;
using static Laniakea.Customization.Wayfinder.WayfinderSettings;

namespace Laniakea.Customization.Wayfinder;

/// <summary>The World &amp; HUD page. The preview and the panels read this same object. It starts with the Explorer profile's values.</summary>
public sealed class WorldSettings
{
    [Section("World display", Icon = Icon.Globe)]
    [WayfinderToggle]                           public bool ShowCompass = true;
    [WayfinderToggle]                           public bool ShowObjectiveMarker = true;
    [WayfinderToggle(Description = ForYourMod)] public bool ShowGatheringNodes = true;

    [WayfinderSlider(100, 1000, Step = 50, Suffix = " m", EnableIf = nameof(ShowGatheringNodes), Description = ForYourMod)]
    public int MapMarkerRange = 500;

    [Section("HUD", Icon = Icon.Monitor)]
    [WayfinderSlider(75, 125, Suffix = "%", Label = "HUD scale")]   public int HudScale = 100;
    [WayfinderSlider(20, 100, Suffix = "%", Label = "HUD opacity")] public int HudOpacity = 90;
    [WayfinderToggle]                                            public bool ShowStaminaBar = true;
    [WayfinderToggle(Description = ForYourMod)]                  public bool ShowInteractionPrompt = true;

    // The preview's "value" is this whole object, so it has no values of its own to keep in step.
    [Section("Live preview", Icon = Icon.Monitor, Column = 1)]
    [HudPreview] public WorldSettings Preview => this;
}
