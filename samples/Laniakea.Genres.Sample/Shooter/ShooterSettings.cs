using System.Numerics;

namespace Laniakea.Genres.Shooter;

// A tactical 5v5 shooter menu ("Arctic Ops" theme). UI only: the fields are what
// a mod would read. Shows: groups, tabs, EnableIf/ShowIf, OptionsOf (the gear),
// keybinds, hotkeys, ranges, flags dropdowns, zone picker, lists, buttons, labels.
public sealed class ShooterSettings
{
    // ── Combat / Aim assist ─────────────────────────────────────────────

    [Page("Aim assist", Group = "Combat", Icon = Icon.Aim)]
    [Tab("Rifles")]
    [Section("Targeting", Icon = Icon.Crosshair, EnableIf = nameof(AimEnabled))]
    [Toggle(Label = "Enabled", Hotkey = Key.F1)] public bool AimEnabled = true;
    [Keybind(Label = "Aim key")]               public Bind  AimKey = new(Key.Mouse5, BindMode.Hold);
    [Slider(0, 30, Step = 0.5f, Format = "0.0°", Label = "Field of view")]
                                               public float RifleFov = 6;
    [Slider(0, 1, Step = 0.01f, Label = "Smoothing")]
                                               public float RifleSmooth = 0.7f;
    [Dropdown("Closest to crosshair", "Lowest health", "Closest distance", "Most dangerous")]
                                               public int   Priority;
    [Toggle(Label = "Auto switch target")]     public bool  AutoSwitch;
    [Slider(0, 600, Suffix = " ms", Label = "Switch delay", ShowIf = nameof(AutoSwitch))]
                                               public int   RifleSwitchDelay = 200;

    [Section("Aim point", Column = 1)]
    [ZonePicker(Zones = [Zone.Head, Zone.Neck, Zone.Chest, Zone.Stomach])]
                                               public Zone  RifleZone = Zone.Head;
    [Toggle(Label = "Closest bone instead")]   public bool  ClosestBone;

    [Tab("Snipers")]
    [Section("Snipers", Icon = Icon.Crosshair)]
    [Toggle(Label = "Use separate settings")]  public bool  SniperOwn = true;
    [Slider(0, 30, Step = 0.5f, Format = "0.0°", Label = "Field of view", EnableIf = nameof(SniperOwn))]
                                               public float SniperFov = 3;
    [Toggle(Label = "Only when scoped", EnableIf = nameof(SniperOwn))]
                                               public bool  SniperScoped = true;
    [Toggle(Label = "Quick scope helper", EnableIf = nameof(SniperOwn))]
                                               public bool  QuickScope;
    [Section("Aim point", Column = 1)]
    [ZonePicker(Zones = [Zone.Head, Zone.Chest])] public Zone SniperZone = Zone.Chest;

    [Tab("Pistols")]
    [Section("Pistols", Icon = Icon.Crosshair)]
    [Toggle(Label = "Use separate settings")]  public bool  PistolOwn;
    [Slider(0, 30, Step = 0.5f, Format = "0.0°", Label = "Field of view", EnableIf = nameof(PistolOwn))]
                                               public float PistolFov = 8;
    [Toggle(Label = "Auto pistol (hold to fire)")] public bool AutoPistol = true;

    // ── Combat / Trigger & recoil ───────────────────────────────────────

    [Page("Trigger & recoil", Group = "Combat", Icon = Icon.Bolt)]
    [Section("Trigger", Icon = Icon.Bolt, EnableIf = nameof(Trigger))]
    [Toggle(Label = "Trigger", Hotkey = Key.F2)] public bool Trigger;
    [Keybind(Label = "Trigger key")]           public Bind  TriggerKey = new(Key.Mouse4, BindMode.Hold);
    [Slider(0, 250, Suffix = " ms", Label = "Reaction time")]
                                               public int   Reaction = 60;
    // [Slider] on a Vector2: a range with two handles.
    [Slider(0, 120, Format = "0", Suffix = " ms", Label = "Random extra delay")]
                                               public Vector2 TriggerJitter = new(5, 35);
    [Toggle(Label = "Wait until accurate")]    public bool  TriggerAccurate = true;

    [Section("Recoil", Icon = Icon.Sliders, Column = 1)]
    [Toggle(Label = "Recoil control")]         public bool  Rcs = true;
    [Slider(0, 100, Suffix = "%", Label = "Horizontal", EnableIf = nameof(Rcs))] public int RcsX = 70;
    [Slider(0, 100, Suffix = "%", Label = "Vertical", EnableIf = nameof(Rcs))]   public int RcsY = 90;
    [Dropdown(Label = "Weapons", EnableIf = nameof(Rcs))]
                                               public Weapons RcsWeapons = Weapons.Rifles | Weapons.Smgs;

    // ── Visuals / Players ───────────────────────────────────────────────

    [Page("Players", Group = "Visuals", Icon = Icon.Eye)]
    [Section("Boxes", Icon = Icon.Eye)]
    [Color]                                    public Vector4 EnemyColor = new(1.00f, 0.30f, 0.37f, 1);
    [Toggle(Label = "Boxes", Description = "The gear opens the box options.")]
                                               public bool    Boxes = true;
    [Dropdown(OptionsOf = nameof(Boxes))]      public BoxKind BoxKind = BoxKind.Corners;
    [Toggle(Label = "Filled", OptionsOf = nameof(Boxes))] public bool BoxFilled;
    [Toggle(Label = "Skeleton")]               public bool    Skeleton = true;
    [Toggle(Label = "Head circle")]            public bool    HeadCircle;
    [Toggle(Label = "Snaplines")]              public bool    Snaplines;

    [Section("Labels", Icon = Icon.Layers)]
    [Toggle] public bool Names = true;
    [Toggle(Label = "Health bar")]             public bool    HealthBar = true;
    [Toggle(Label = "Armor bar")]              public bool    ArmorBar = true;
    [Dropdown(Label = "Weapon")]               public WeaponLabel Weapon = WeaponLabel.Icon;
    [Dropdown(Label = "Flags")]                public Flags   PlayerFlags = Flags.Scoped | Flags.Defusing | Flags.Flashed;

    [Section("Filters", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Teammates")]              public bool    Teammates;
    [Color(Label = "Teammate colour", ShowIf = nameof(Teammates))]
                                               public Vector4 TeamColor = new(0.32f, 0.89f, 0.69f, 1);
    [Toggle(Label = "Only visible")]           public bool    OnlyVisible;
    [Slider(0, 300, Step = 5, Suffix = " m", Label = "Distance")]
                                               public Vector2 Distance = new(0, 120);
    [Toggle(Label = "Sound ESP", Description = "Show footsteps you can hear as rings.")]
                                               public bool    SoundEsp;

    [Section("Chams", Icon = Icon.Layers, Column = 1, Collapsed = true)]
    [Toggle(Label = "Enabled")]                public bool    Chams;
    [Dropdown(Label = "Material")]             public Material ChamsMaterial = Material.Flat;
    [Color(Label = "Visible")]                 public Vector4 ChamsVisible = new(0.22f, 0.78f, 0.96f, 1);
    [Color(Label = "Hidden")]                  public Vector4 ChamsHidden = new(0.22f, 0.78f, 0.96f, 0.35f);

    // ── Visuals / World ─────────────────────────────────────────────────

    [Page("World", Group = "Visuals", Icon = Icon.Globe)]
    [Section("Objective", Icon = Icon.Bolt)]
    [Toggle(Label = "Bomb timer")]             public bool BombTimer = true;
    [Toggle(Label = "Defuse kit warning")]     public bool KitWarning = true;
    [Toggle(Label = "Plant zones")]            public bool PlantZones;

    [Section("Grenades", Icon = Icon.Sun)]
    [Toggle(Label = "Trajectory")]             public bool    Trajectory = true;
    [Color(Label = "Line colour")]             public Vector4 TrajectoryColor = new(0.56f, 0.86f, 1f, 1);
    [Toggle(Label = "Smoke & fire radius")]    public bool    UtilityRadius = true;

    [Section("Removals", Icon = Icon.Eye, Column = 1)]
    [Toggle(Label = "Reduce flash")]           public bool NoFlash = true;
    [Slider(0, 100, Suffix = "%", Label = "Flash limit", ShowIf = nameof(NoFlash))] public int FlashLimit = 25;
    [Toggle(Label = "No scope overlay")]       public bool NoScope;
    [Toggle(Label = "No visual punch")]        public bool NoPunch = true;
    [Slider(60, 130, Format = "0°", Label = "Camera FOV")] public int CameraFov = 90;

    // ── Misc ────────────────────────────────────────────────────────────

    [Page("Utility", Group = "Misc", Icon = Icon.Gear)]
    [Section("Movement", Icon = Icon.Move)]
    [Toggle(Label = "Bunny hop")]              public bool BunnyHop;
    [Toggle(Label = "Auto strafe")]            public bool AutoStrafe;
    [Slider(0, 100, Suffix = "%", Label = "Strafe strength", EnableIf = nameof(AutoStrafe))] public int StrafeStrength = 65;

    [Section("Match", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Auto accept match")]      public bool AutoAccept = true;
    [Toggle(Label = "Reveal ranks in lobby")]  public bool RevealRanks = true;

    [Section("HUD", Icon = Icon.Monitor)]
    [Toggle(Label = "Kill feed", Description = "A panel that stays on screen with the menu closed. Drag it while the menu is open.")]
                                               public bool KillFeed = true;
    [Toggle(Label = "FOV circle", Description = "The aim assist's field of view, drawn in the middle of the screen.")]
                                               public bool FovCircle = true;

    [Section("Lobby", Icon = Icon.User, Column = 1)]
    [TextList(Placeholder = "player name", Label = "Friends", Description = "ESP marks them as friendly and the aim assist skips them.")]
                                               public List<string> Friends = ["Nova", "Kestrel"];
    [Dropdown(Label = "Region", Description = "Used by the match ID tool below.")] public Region Region = Region.Europe;
    [Button("Copy match ID", Label = "Match")] public void CopyMatch() => LaniakeaMenu.Notify("Match ID copied (pretend)", NoticeKind.Success);

    [Section("Safety", Icon = Icon.Power)]
    // ShooterMenu.cs answers this press with menu.Set, so the change is saved and undoable.
    [Button("Panic: all off", Style = ButtonStyle.Danger, Confirm = true)]
    public void AllOff() { }
}

[Flags] public enum Weapons { None = 0, Pistols = 1, Rifles = 2, Smgs = 4, Snipers = 8, Heavy = 16 }
[Flags] public enum Flags { None = 0, Scoped = 1, Flashed = 2, Defusing = 4, Reloading = 8, HasBomb = 16 }
public enum BoxKind { Full, Corners, ThreeD }
public enum WeaponLabel { Off, Text, Icon }
public enum Material { Flat, Glow, Metallic }
public enum Region { Europe, NorthAmerica, Asia, Oceania }
