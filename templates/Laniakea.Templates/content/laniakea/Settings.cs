using System.Numerics;
using Laniakea;

namespace TemplateApp;

/// <summary>Every field with an attribute is a row in the menu, saved automatically.</summary>
public sealed class Settings
{
    [Page("Main", Icon = Icon.Sliders)]
    [Section("General", Icon = Icon.Bolt)]
#if (languageSwitch)
    [Dropdown("English", "Deutsch"), NotShared] public int Language;
#endif
    [Toggle(Hotkey = Key.F6)]           public bool Enabled = true;
    [Slider(0, 100, Suffix = "%")]      public int Strength = 50;
    [Color]                             public Vector4 Colour = new(0.49f, 0.42f, 1f, 1f);
    [Dropdown("Low", "Medium", "High")] public int Quality = 1;

    [Section("HUD", Icon = Icon.Layers, Column = 1)]
    [Toggle(Label = "Show the HUD panel")] public bool ShowHud = true;
    [Volume]                               public float Volume = 0.8f;

    [Page("Settings")]
    [Section("Input")]
    [Toggle(Label = "Keyboard navigation"), NotShared]
    public bool KeyboardNavigation; // Off until the player opts in.
}
