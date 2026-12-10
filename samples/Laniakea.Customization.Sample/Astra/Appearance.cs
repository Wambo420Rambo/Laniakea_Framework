using System.Numerics;
using Laniakea.Customization.Astra.Controls;

namespace Laniakea.Customization.Astra;

public enum SidebarArtwork { Orbit, Nebula, Minimal }

/// <summary>The Appearance page. AstraTheme turns these values into colours and sizes; AstraScene draws the artwork.</summary>
public sealed class Appearance
{
    [Section("Look", Icon = Icon.Palette)]
    [AccentPicker(Label = "Accent color")]                          public Vector4 Accent = AccentPickerControl.Violet;
    [ArtworkPicker(Label = "Sidebar artwork")]                      public SidebarArtwork Artwork = SidebarArtwork.Orbit;
    [AstraSlider(50, 100, Suffix = "%", Label = "Sidebar opacity")] public int SidebarOpacity = 85;
    [AstraToggle(Label = "Compact navigation")]                     public bool CompactNavigation;
    [AstraToggle(Label = "Motion effects")]                         public bool MotionEffects = true;

    [Section("Preview", Icon = Icon.Eye, Column = 1)]
    [AppearancePreview] public SidebarArtwork Preview => Artwork;

    /// <summary>Back to the values above. Nothing outside this page changes.</summary>
    public void Reset()
    {
        var defaults = new Appearance();
        Accent = defaults.Accent;
        Artwork = defaults.Artwork;
        SidebarOpacity = defaults.SidebarOpacity;
        CompactNavigation = defaults.CompactNavigation;
        MotionEffects = defaults.MotionEffects;
    }
}
