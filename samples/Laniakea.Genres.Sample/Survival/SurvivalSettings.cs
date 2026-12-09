using System.Numerics;

namespace Laniakea.Genres.Survival;

// An open-world survival game menu ("Overgrowth" theme): loot and animal ESP,
// resource helpers, building, a crafting queue (a list the user edits), map markers.
public sealed class SurvivalSettings
{
    // ── World / Loot ────────────────────────────────────────────────────

    [Page("Loot", Group = "World", Icon = Icon.Layers)]
    [Section("Containers", Icon = Icon.Layers)]
    [Toggle(Label = "Show containers")]        public bool      Containers = true;
    [Dropdown(Label = "Kinds", OptionsOf = nameof(Containers))]
                                               public LootKinds ContainerKinds = LootKinds.Crates | LootKinds.Military | LootKinds.Airdrops;
    [Toggle(Label = "Hide looted", OptionsOf = nameof(Containers))]
                                               public bool      HideLooted = true;
    [Slider(10, 500, Step = 10, Suffix = " m", Label = "Range")]
                                               public int       LootRange = 150;

    [Section("Item filter", Icon = Icon.Search)]
    [Dropdown(Label = "Minimum rarity")]       public Rarity    MinRarity = Rarity.Uncommon;
    [TextList(Placeholder = "item name", Label = "Always show", Description = "Shown at any distance and rarity.")]
                                               public List<string> Wishlist = ["Rifle body", "Medkit", "Night goggles"];
    [Toggle(Label = "Show item price")]        public bool      ItemPrice = true;

    [Section("Colours", Icon = Icon.Palette, Column = 1)]
    [Color(Label = "Common")]                  public Vector4 CommonColor   = new(0.75f, 0.73f, 0.66f, 1);
    [Color(Label = "Uncommon")]                public Vector4 UncommonColor = new(0.55f, 0.83f, 0.42f, 1);
    [Color(Label = "Rare")]                    public Vector4 RareColor     = new(0.33f, 0.62f, 1.00f, 1);
    [Color(Label = "Epic")]                    public Vector4 EpicColor     = new(0.75f, 0.45f, 1.00f, 1);
    [Color(Label = "Legendary")]               public Vector4 LegendColor   = new(0.95f, 0.66f, 0.23f, 1);

    // ── World / Wildlife & players ──────────────────────────────────────

    [Page("Wildlife & players", Group = "World", Icon = Icon.Eye)]
    [Section("Animals", Icon = Icon.Eye)]
    [Toggle(Label = "Show animals")]           public bool    Animals = true;
    [Dropdown(Label = "Kinds", EnableIf = nameof(Animals))]
                                               public Animal  AnimalKinds = Animal.Bear | Animal.Wolf | Animal.Boar;
    [Toggle(Label = "Predator warning", Description = "A notice when a wolf or bear starts stalking you.")]
                                               public bool    HuntedWarning = true;
    [Section("Players", Icon = Icon.User, Column = 1)]
    [Toggle(Label = "Show players")]           public bool    Players = true;
    [Toggle(Label = "Show sleepers")]          public bool    Sleepers;
    [Toggle(Label = "Held item")]              public bool    HeldItem = true;
    [Slider(0, 400, Step = 10, Suffix = " m", Label = "Distance")]
                                               public Vector2 PlayerRange = new(0, 250);

    // ── Character / Stats ───────────────────────────────────────────────

    [Page("Survival", Group = "Character", Icon = Icon.User)]
    [Section("Needs", Icon = Icon.User)]
    [Toggle(Label = "No hunger")]              public bool NoHunger;
    [Toggle(Label = "No thirst")]              public bool NoThirst;
    [Toggle(Label = "Ignore cold & heat")]     public bool NoTemperature = true;
    [Slider(0.25f, 3, Step = 0.25f, Format = "0.00x", Label = "Stamina regen")]
                                               public float StaminaRegen = 1.5f;

    [Section("Gathering", Icon = Icon.Bolt)]
    [Slider(1, 10, Format = "0x", Label = "Gather multiplier")]
                                               public int  GatherRate = 2;
    [Toggle(Label = "Auto pick up")]           public bool AutoPickup = true;
    [Toggle(Label = "Instant chop & mine")]    public bool InstantGather;

    [Section("Status", Icon = Icon.Monitor, Column = 1)]
    // [Progress] shows a value your code sets (here: a pretend day/night clock).
    [Progress(0, 24, Format = "0.0", Suffix = " h")] public float TimeOfDay => (float)(DateTime.Now.TimeOfDay.TotalMinutes / 60.0 % 24);
    [Label(Accent = true)]                     public string Weather => DateTime.Now.Minute % 3 == 0 ? "Rain" : "Clear";
    [Label]                                    public string Server  => "EU Forest #3 · 87/100";

    // ── Character / Building & crafting ─────────────────────────────────

    [Page("Building", Group = "Character", Icon = Icon.Folder)]
    [Section("Building", Icon = Icon.Folder)]
    [Toggle(Label = "Free placement")]         public bool FreePlace;
    [Toggle(Label = "Snap grid")]              public bool SnapGrid = true;
    [Slider(0.25f, 4, Step = 0.25f, Suffix = " m", Label = "Grid size", ShowIf = nameof(SnapGrid))]
                                               public float GridSize = 1;
    [Dropdown(Label = "Default tier")]         public Tier  BuildTier = Tier.Wood;
    [Keybind(Label = "Rotate piece")]          public Bind  RotateKey = new(Key.R);

    [Section("Auto-craft queue", Icon = Icon.Layers, Column = 1)]
    // A list the user edits: add, remove, drag to reorder. Each item is a small settings class.
    [ListOf(typeof(CraftJob), Max = 12, TitleFrom = nameof(CraftJob.Item), Description = "Made top to bottom by the auto-crafter.")]
    public List<CraftJob> Queue = [new() { Item = "Bandage", Amount = 5 }, new() { Item = "Arrow", Amount = 20 }];
    [Toggle(Label = "Instant craft")]          public bool InstantCraft = true;
    [Toggle(Label = "Ignore requirements")]    public bool NoRequirements;
    [Button("Craft everything", Label = "Queue")] public void CraftAll() => LaniakeaMenu.Notify($"Crafting {Queue.Sum(j => j.Amount)} items (pretend)", NoticeKind.Success);

    // ── Map ─────────────────────────────────────────────────────────────

    [Page("Map", Group = "World", Icon = Icon.Globe)]
    [Section("Markers", Icon = Icon.Globe)]
    [ListOf(typeof(Marker), Max = 20, TitleFrom = nameof(Marker.Name))]
    public List<Marker> Markers = [new() { Name = "Base", X = 30, Y = 60 }, new() { Name = "Airfield", X = 72, Y = 25 }];

    [Section("Minimap", Icon = Icon.Radar, Column = 1)]
    [Toggle(Label = "Minimap panel")]          public bool  Minimap = true;
    [Slider(0.5f, 3, Step = 0.25f, Format = "0.00x", Label = "Zoom")] public float MapZoom = 1;
    [Toggle(Label = "Show markers")]           public bool  MapMarkers = true;

    [Section("Danger zones", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Radiation")]              public bool    Radiation = true;
    [Toggle(Label = "Traps & turrets")]        public bool    Traps = true;
    [Color(Label = "Danger colour")]           public Vector4 DangerColor = new(0.91f, 0.35f, 0.24f, 0.8f);
}

/// <summary>One crafting job: its attributes make the inline editor.</summary>
public sealed class CraftJob
{
    [Dropdown(ItemsFrom = nameof(Recipes))]    public string Item = "Bandage";
    [Number(1, 100)]                           public int    Amount = 1;
    [Toggle(Label = "Repeat")]                 public bool   Repeat;

    public IEnumerable<string> Recipes => ["Bandage", "Arrow", "Torch", "Spear", "Wooden wall", "Campfire", "Medkit"];
}

/// <summary>A map marker shown on the minimap panel.</summary>
public sealed class Marker
{
    [Text]                                     public string  Name = "Marker";
    [Slider(0, 100, Format = "0")]             public float   X = 50;
    [Slider(0, 100, Format = "0")]             public float   Y = 50;
    [Color]                                    public Vector4 Colour = new(0.95f, 0.66f, 0.23f, 1);
}

[Flags] public enum LootKinds { None = 0, Crates = 1, Barrels = 2, Military = 4, Airdrops = 8, Stashes = 16 }
[Flags] public enum Animal { None = 0, Deer = 1, Boar = 2, Wolf = 4, Bear = 8, Chicken = 16 }
public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }
public enum Tier { Twig, Wood, Stone, Metal, Armoured }
