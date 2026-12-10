namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// A named set of values. <see cref="Apply"/> changes only what the profile lists;
/// <see cref="IsActive"/> says whether the settings still have those values.
/// </summary>
public sealed record Profile(string Name, string[] Values, Action<WayfinderSettings> Apply, Func<WayfinderSettings, bool> IsActive)
{
    public static readonly Profile Explorer = new("Explorer",
        ["All world displays on, auto-pickup off", "HUD scale 100%, HUD opacity 90%"],
        settings =>
        {
            settings.World.ShowCompass = true;
            settings.World.ShowObjectiveMarker = true;
            settings.World.ShowGatheringNodes = true;
            settings.Gameplay.EnableAutoPickup = false;
            settings.World.HudScale = 100;
            settings.World.HudOpacity = 90;
        },
        settings => settings is
        {
            World: { ShowCompass: true, ShowObjectiveMarker: true, ShowGatheringNodes: true, HudScale: 100, HudOpacity: 90 },
            Gameplay.EnableAutoPickup: false,
        });

    public static readonly Profile MinimalHud = new("Minimal HUD",
        ["Compass on, objective marker off,", "gathering nodes off", "HUD scale 90%, HUD opacity 65%"],
        settings =>
        {
            settings.World.ShowCompass = true;
            settings.World.ShowObjectiveMarker = false;
            settings.World.ShowGatheringNodes = false;
            settings.World.HudScale = 90;
            settings.World.HudOpacity = 65;
        },
        settings => settings.World is
            { ShowCompass: true, ShowObjectiveMarker: false, ShowGatheringNodes: false, HudScale: 90, HudOpacity: 65 });

    public static readonly Profile Accessibility = new("Accessibility",
        ["High contrast on, reduce motion on", "HUD scale 115%, HUD opacity 100%"],
        settings =>
        {
            settings.HighContrast = true;
            settings.ReduceMotion = true;
            settings.World.HudScale = 115;
            settings.World.HudOpacity = 100;
        },
        settings => settings is { HighContrast: true, ReduceMotion: true, World: { HudScale: 115, HudOpacity: 100 } });

    /// <summary>The HUD with this profile on a fresh menu, for the picture on its card.</summary>
    public WorldSettings Preview { get; } = PreviewOf(Apply);

    private static WorldSettings PreviewOf(Action<WayfinderSettings> apply)
    {
        var settings = new WayfinderSettings();
        apply(settings);
        return settings.World;
    }

    public static readonly Profile[] All = [Explorer, MinimalHud, Accessibility];

    /// <summary>The name of the profile the settings match, or "Custom" after a change by hand.</summary>
    public static string ActiveName(WayfinderSettings settings)
    {
        foreach (var profile in All)
            if (profile.IsActive(settings)) return profile.Name;
        return "Custom";
    }
}
