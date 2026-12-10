namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// Everything Wayfinder saves. Each settings page is a class of its own, so a page can be
/// read, tested and copied without the others.
/// </summary>
public sealed class WayfinderSettings
{
    /// <summary>The help text of settings that only a real mod would act on.</summary>
    public const string ForYourMod = "Sample setting: a real mod would read this value.";

    [Page("Gameplay", Icon = Icon.Bolt)]
    public GameplaySettings Gameplay = new();

    [Page("World & HUD", Icon = Icon.Eye)]
    public WorldSettings World = new();

    [Page("Controls", Icon = Icon.Sliders)]
    public ControlSettings Controls = new();

    // [Saved] keeps a value in the settings file without a row of its own.
    // The Profiles page draws these two.
    [Saved] public bool HighContrast;
    [Saved] public bool ReduceMotion;
}
