using Laniakea.Customization.Astra.Controls;

namespace Laniakea.Customization.Astra;

public enum LoadoutSlot { Primary, Secondary, Utility }

/// <summary>The three presets, and Custom for any other combination.</summary>
public enum LoadoutPreset { Balanced, Precision, Support, Custom }

/// <summary>The Loadout page. The equipment is made up: a mod would read the three slots.</summary>
public sealed class Loadout
{
    private static readonly Dictionary<LoadoutPreset, (string Primary, string Secondary, string Utility)> Presets = new()
    {
        [LoadoutPreset.Balanced] = ("Pulse Rifle", "Sidearm", "Beacon"),
        [LoadoutPreset.Precision] = ("Precision Rifle", "Sidearm", "Shield"),
        [LoadoutPreset.Support] = ("Support Tool", "Scanner", "Med Kit"),
    };

    /// <summary>
    /// Worked out from the slots instead of stored, so it can never disagree with them:
    /// change a slot by hand and it reads Custom. Setting it fills all three slots.
    /// </summary>
    [Section("Presets", Icon = Icon.Layers)]
    [PresetSelector]
    public LoadoutPreset Preset
    {
        get
        {
            foreach (var (preset, slots) in Presets)
                if (slots == (Primary, Secondary, Utility)) return preset;
            return LoadoutPreset.Custom;
        }
        set
        {
            if (Presets.TryGetValue(value, out var slots)) (Primary, Secondary, Utility) = slots;
        }
    }

    [Section("Equipment", Icon = Icon.Shield, Column = 1)]
    [LoadoutSlotSelector] public LoadoutSlot Slot = LoadoutSlot.Primary;

    // Only the selected slot's stepper shows.
    [AstraStepper("Pulse Rifle", "Precision Rifle", "Support Tool", Label = "Primary tool", ShowIf = nameof(EditsPrimary))]
    public string Primary = "Pulse Rifle";

    [AstraStepper("Sidearm", "Scanner", "Repair Kit", Label = "Secondary tool", ShowIf = nameof(EditsSecondary))]
    public string Secondary = "Sidearm";

    [AstraStepper("Shield", "Beacon", "Med Kit", Label = "Utility slot", ShowIf = nameof(EditsUtility))]
    public string Utility = "Beacon";

    public bool EditsPrimary => Slot == LoadoutSlot.Primary;
    public bool EditsSecondary => Slot == LoadoutSlot.Secondary;
    public bool EditsUtility => Slot == LoadoutSlot.Utility;

    /// <summary>What <paramref name="preset"/> puts in the three slots (not for Custom).</summary>
    public static (string Primary, string Secondary, string Utility) SlotsOf(LoadoutPreset preset) => Presets[preset];

    /// <summary>What is in <paramref name="slot"/>.</summary>
    public string ItemIn(LoadoutSlot slot) => slot switch
    {
        LoadoutSlot.Primary => Primary,
        LoadoutSlot.Secondary => Secondary,
        _ => Utility,
    };
}
