using System.Numerics;
using Laniakea;

// The whole menu: the pages and options a typical game overlay menu offers,
// in Laniakea UI's style. It is a UI mock-up only: nothing here reads, writes or
// sends anything to a game. Your own code reads these fields.
public sealed class Settings
{
    // ── Combat / Aimbot ─────────────────────────────────────────────────

    [Page("Aimbot", Group = "Combat", Icon = Icon.Aim)]
    // EnableIf on the card dims every row but Enabled itself while Enabled is off.
    [Section("Targeting", Icon = Icon.Crosshair, EnableIf = nameof(Enabled))]
    [Toggle]                                    public bool  Enabled     = true;
    [Keybind]                                   public Bind  AimKey      = new(Key.Mouse5, BindMode.Hold);
    [Slider(0, 180, Format = "0°", Label = "Field of view",
        Description = "How far from the crosshair a target can be. Click the number to type one.")]
                                                public float Fov         = 42;
    [Slider(0, 1, Step = 0.01f, Description = "Higher is slower and looks more human.")]
                                                public float Smoothing   = 0.65f;
    [Dropdown("Closest enemy", "Lowest health", "Crosshair")]
                                                public int   TargetMode;
    [Slider(0, 500, Suffix = " ms", Label = "Switch delay")]
                                                public int   SwitchDelay = 150;

    [Section("Filters", Icon = Icon.Shield)]
    [Toggle]                                    public bool  VisibleOnly    = true;
    [Toggle]                                    public bool  TeamCheck      = true;
    [Toggle(Label = "Ignore when flashed")]     public bool  FlashCheck     = true;
    [Toggle(Label = "Ignore through smoke")]    public bool  SmokeCheck     = true;
    [Toggle(Label = "Ignore while jumping")]    public bool  JumpCheck;
    [Slider(0, 1000, Suffix = " ms", Label = "Delay after kill")]
                                                public int   KillDelay      = 250;

    [Section("Aim point", Column = 1)]
    // Click a body part or a row; Zones picks which parts are offered (all seven if left out).
    [ZonePicker(Zones = [Zone.Head, Zone.Neck, Zone.Chest, Zone.Stomach, Zone.Arms, Zone.Legs])]
    public Zone AimZone = Zone.Head;

    [Section("FOV circle", Icon = Icon.Eye, Column = 1)]
    [Toggle(Label = "Draw FOV circle")]         public bool    DrawFov   = true;
    [Slider(20, 400, Suffix = " px", Label = "Circle radius")]
                                                public int     FovRadius = 120;
    [Color(Label = "Circle colour")]            public Vector4 FovColor  = new(1, 1, 1, 0.25f);

    // ── Combat / Triggerbot ─────────────────────────────────────────────

    [Page("Triggerbot", Group = "Combat", Icon = Icon.Bolt)]
    [Section("Trigger", Icon = Icon.Bolt)]
    // Hotkey: F6 flips it from anywhere and shows "Triggerbot on/off"; the row shows the key, click it to rebind.
    [Toggle(Label = "Triggerbot", Hotkey = Key.F6)] public bool    TriggerEnabled;
    // A Bind is a key plus a mode (Hold, Toggle, Always, Off); read settings.TriggerKey.IsActive.
    [Keybind(Label = "Trigger key")]            public Bind        TriggerKey    = new(Key.Mouse4, BindMode.Hold);
    [Separator("Timing")]
    [Slider(0, 300, Suffix = " ms", Label = "First shot delay")]
                                                public int         FirstShotDelay = 40;
    [Slider(0, 500, Suffix = " ms", Label = "Time between shots")]
                                                public int         ShotInterval   = 120;
    [Slider(0, 100, Suffix = " ms", Label = "Random delay")]
                                                public int         RandomDelay    = 15;

    [Section("Conditions", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Visible only")]            public bool TriggerVisibleOnly = true;
    [Toggle(Label = "Team check")]              public bool TriggerTeamCheck   = true;
    [Toggle(Label = "Scoped only (snipers)")]   public bool ScopedOnly         = true;
    [Toggle(Label = "Ignore when flashed")]     public bool TriggerFlashCheck  = true;
    [Toggle(Label = "Only when standing still")]
                                                public bool StandingOnly;

    // ── Combat / Recoil ─────────────────────────────────────────────────

    [Page("Recoil", Group = "Combat", Icon = Icon.Crosshair)]
    [Section("Recoil control", Icon = Icon.Sliders)]
    [Toggle(Label = "Enabled")]                 public bool  RecoilEnabled = true;
    [Slider(0, 100, Suffix = "%", Label = "Horizontal")]
                                                public int   RecoilX       = 80;
    [Slider(0, 100, Suffix = "%", Label = "Vertical")]
                                                public int   RecoilY       = 95;
    [Slider(1, 10, Label = "Start after shot")] public int   RecoilStart   = 2;
    [Slider(0, 1, Step = 0.01f, Label = "Smoothing")]
                                                public float RecoilSmooth  = 0.35f;
    [Toggle(Label = "FOV follows recoil")]      public bool  RecoilFov     = true;

    [Section("Weapons", Icon = Icon.Layers)]
    [Dropdown(Label = "Apply to")]              public WeaponClass RecoilWeapons    = WeaponClass.Rifles | WeaponClass.SubmachineGuns | WeaponClass.Heavy;
    [Toggle(Label = "Also without aimbot")]     public bool        RecoilStandalone = true;

    [Section("Crosshair", Icon = Icon.Crosshair, Column = 1)]
    [Toggle(Label = "Recoil crosshair")]        public bool           RecoilCrosshair = true;
    [Dropdown(Label = "Style", EnableIf = nameof(RecoilCrosshair))]
                                                public CrosshairStyle CrosshairStyle  = CrosshairStyle.Cross;
    [Color(Label = "Colour", EnableIf = nameof(RecoilCrosshair))]
                                                public Vector4        CrosshairColor  = new(0.31f, 0.84f, 0.64f, 1);
    // A custom control (ColorWheel.cs), made only from Laniakea UI's public API.
    [ColorWheel(Label = "Outline", EnableIf = nameof(RecoilCrosshair))]
                                                public Vector4        CrosshairOutline = new(0f, 0f, 0f, 0.6f);
    [Slider(2, 16, Suffix = " px", Label = "Size", EnableIf = nameof(RecoilCrosshair))]
                                                public int            CrosshairSize   = 6;
    [Toggle(Label = "Sniper crosshair")]        public bool           SniperCrosshair = true;

    // ── Visuals / Players ───────────────────────────────────────────────

    [Page("Players", Group = "Visuals", Icon = Icon.Eye)]
    [Section("Boxes")]
    [Color]                                     public Vector4  BoxColor     = new(1, 0, 0, 1);
    [Toggle(Label = "Show boxes", Description = "The gear beside the label opens the box options.")]
                                                public bool     Boxes        = true;
    [Dropdown(OptionsOf = nameof(Boxes))]       public BoxStyle BoxStyle     = BoxStyle.Corners;
    [Slider(1, 4, Step = 0.5f, Suffix = " px", Label = "Thickness", OptionsOf = nameof(Boxes))]
                                                public float    BoxThickness = 1.5f;
    [Toggle(Label = "Outline", OptionsOf = nameof(Boxes))]
                                                public bool     BoxOutline   = true;
    [Slider(0, 60, Suffix = "%", Label = "Fill", OptionsOf = nameof(Boxes))]
                                                public int      BoxFill      = 10;

    [Section("Info", Icon = Icon.Layers)]
    [Toggle]                                    public bool        Names     = true;
    [Toggle]                                    public bool        HealthBar = true;
    [Toggle]                                    public bool        ArmorBar;
    [Dropdown(Label = "Weapon")]                public WeaponLabel WeaponLabel = WeaponLabel.Icon;
    [Toggle]                                    public bool        Distance;
    [Dropdown(Label = "Flags")]                 public PlayerFlags PlayerFlags = PlayerFlags.Scoped | PlayerFlags.Flashed | PlayerFlags.Defusing;

    [Section("Skeleton & arrows", Icon = Icon.User, Column = 1)]
    [Toggle(Label = "Skeleton")]                public bool           Skeleton      = true;
    [Color(Label = "Colour", OptionsOf = nameof(Skeleton))]
                                                public Vector4        SkeletonColor = new(0.93f, 0.93f, 0.95f, 0.9f);
    [Toggle(Label = "Head dot", OptionsOf = nameof(Skeleton))]
                                                public bool           HeadDot;
    [Toggle(Label = "Snaplines")]               public bool           Snaplines;
    [Dropdown(Label = "From", OptionsOf = nameof(Snaplines))]
                                                public SnaplineOrigin SnaplineFrom  = SnaplineOrigin.Bottom;
    [Toggle(Label = "Off-screen arrows")]       public bool           Arrows        = true;
    [Slider(8, 32, Suffix = " px", Label = "Size", OptionsOf = nameof(Arrows))]
                                                public int            ArrowSize     = 14;

    [Section("Filters", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Show teammates")]          public bool    EspTeammates  = false;
    [Color(Label = "Teammate colour")]          public Vector4 TeamColor     = new(0.31f, 0.84f, 0.64f, 1);
    // [Slider] on a Vector2 is a range: two handles, X = from, Y = to.
    [Slider(0, 500, Step = 10, Suffix = " m", Label = "Distance range")]
                                                public Vector2 DistanceRange = new(0, 150);
    [Toggle(Label = "Fade with distance")]      public bool    FadeWithDistance = true;

    // ── Visuals / Chams ─────────────────────────────────────────────────

    [Page("Chams", Group = "Visuals", Icon = Icon.Layers)]
    [Tab("Players")]
    [Section("Chams", Icon = Icon.Layers)]
    [Toggle(Label = "Enabled")]                 public bool     ChamsEnabled  = true;
    [Dropdown]                                  public Material Material      = Material.Glow;
    [Color(Label = "Visible")]                  public Vector4  ChamsVisible  = new(0.49f, 0.42f, 1.00f, 1);
    [Toggle(Label = "Through walls")]           public bool     ChamsXqz      = true;
    [Color(Label = "Behind walls")]             public Vector4  ChamsHidden   = new(0.49f, 0.42f, 1.00f, 0.35f);

    [Section("Glow", Icon = Icon.Sun, Column = 1)]
    [Toggle(Label = "Enabled")]                 public bool      GlowEnabled  = true;
    [Dropdown(Label = "Style")]                 public GlowStyle GlowStyle    = GlowStyle.Outline;
    [Color(Label = "Enemy")]                    public Vector4   GlowEnemy    = new(1.00f, 0.36f, 0.42f, 0.8f);
    [Color(Label = "Teammate")]                 public Vector4   GlowTeam     = new(0.31f, 0.84f, 0.64f, 0.6f);
    [Toggle(Label = "Colour by health")]        public bool      GlowHealth;
    [Slider(0, 1, Step = 0.05f, Label = "Strength")]
                                                public float     GlowStrength = 0.6f;

    [Tab("Local")]
    [Section("Local player", Icon = Icon.User)]
    [Toggle(Label = "Hands")]                   public bool     HandChams    = true;
    [Dropdown(Label = "Hand material")]         public Material HandMaterial = Material.Flat;
    [Color(Label = "Hand colour")]              public Vector4  HandColor    = new(0.93f, 0.93f, 0.95f, 0.5f);
    [Toggle(Label = "Weapon")]                  public bool     WeaponChams;
    [Color(Label = "Weapon colour")]            public Vector4  WeaponColor  = new(0.31f, 0.84f, 0.64f, 0.8f);

    // ── Visuals / World ─────────────────────────────────────────────────

    [Page("World", Group = "Visuals", Icon = Icon.Globe)]
    [Section("Items", Icon = Icon.Layers)]
    [Toggle(Label = "Dropped weapons")]         public bool    DroppedWeapons  = true;
    [Color(Label = "Weapon colour")]            public Vector4 DroppedColor    = new(0.93f, 0.93f, 0.95f, 0.8f);
    [Toggle(Label = "Grenades in flight")]      public bool    Projectiles     = true;
    [Toggle(Label = "Grenade trajectory")]      public bool    Trajectory      = true;
    [Color(Label = "Trajectory colour")]        public Vector4 TrajectoryColor = new(0.71f, 0.66f, 1.00f, 0.9f);

    [Section("Bomb", Icon = Icon.Bolt)]
    [Toggle(Label = "Bomb timer")]              public bool BombTimer   = true;
    [Toggle(Label = "Defuse timer")]            public bool DefuseTimer = true;
    [Toggle(Label = "Show carrier")]            public bool BombCarrier = true;

    [Section("Utility", Icon = Icon.Globe, Column = 1)]
    [Toggle(Label = "Smoke radius")]            public bool    SmokeRadius   = true;
    [Toggle(Label = "Fire radius")]             public bool    FireRadius    = true;
    [Color(Label = "Fire colour")]              public Vector4 FireColor     = new(1.00f, 0.55f, 0.25f, 0.5f);
    [Slider(1, 10, Step = 0.5f, Suffix = " s", Label = "Fade out")]
                                                public float   UtilityFade   = 2;

    // ── Visuals / View ──────────────────────────────────────────────────

    [Page("View", Group = "Visuals", Icon = Icon.Monitor)]
    [Section("Camera", Icon = Icon.Monitor)]
    [Slider(60, 130, Format = "0°", Label = "Field of view")]
                                                public int   ViewFov          = 90;
    [Slider(54, 90, Format = "0°", Label = "Viewmodel FOV")]
                                                public int   ViewmodelFov     = 68;
    [Toggle(Label = "Third person", Hotkey = Key.V)]
                                                public bool  ThirdPerson;
    [Slider(50, 300, Label = "Camera distance", ShowIf = nameof(ThirdPerson))]
                                                public int   ThirdPersonDistance = 120;

    [Section("Removals", Icon = Icon.Eye)]
    [Toggle(Label = "Reduce flash")]            public bool NoFlash        = true;
    [Slider(0, 100, Suffix = "%", Label = "Max flash", ShowIf = nameof(NoFlash))]
                                                public int  MaxFlash       = 30;
    [Toggle(Label = "No smoke overlay")]        public bool NoSmokeOverlay;
    [Toggle(Label = "No scope overlay")]        public bool NoScopeOverlay;
    [Toggle(Label = "No visual recoil")]        public bool NoVisualRecoil = true;

    [Section("Hit feedback", Icon = Icon.Crosshair, Column = 1)]
    [Toggle(Label = "Hit markers")]             public bool     HitMarkers    = true;
    [Color(Label = "Marker colour")]            public Vector4  HitColor      = new(1, 1, 1, 1);
    [Dropdown(Label = "Hit sound")]             public HitSound HitSound      = HitSound.Click;
    [Slider(0, 100, Suffix = "%", Label = "Volume")]
                                                public int      HitVolume     = 60;
    [Toggle(Label = "Damage numbers")]          public bool     DamageNumbers;

    // ── Visuals / Radar ─────────────────────────────────────────────────

    [Page("Radar", Group = "Visuals", Icon = Icon.Radar)]
    [Section("Radar", Icon = Icon.Radar)]
    [Toggle(Label = "Overlay radar", Description = "The radar panel: drag it while the menu is open; see Program.cs.")]
                                                public bool  RadarEnabled = true;
    [Toggle(Label = "Reveal on game radar")]    public bool  RadarReveal  = true;
    [Slider(10, 200, Suffix = " m", Label = "Range")]
                                                public int   RadarRange   = 60;
    [Slider(0.5f, 4, Step = 0.25f, Suffix = "×", Label = "Zoom")]
                                                public float RadarZoom    = 1.5f;
    [Toggle(Label = "Rotate with view")]        public bool  RadarRotate  = true;
    [Toggle(Label = "Fill", Description = "Off: only the outline and the dots show over the game.")]
                                                public bool  RadarFill    = true;
    [Slider(0, 100, Suffix = "%", Label = "Opacity", EnableIf = nameof(RadarFill))]
                                                public int   RadarOpacity = 85;

    [Section("Style", Icon = Icon.Sliders, Column = 1)]
    [Dropdown]                                  public RadarShape RadarShape = RadarShape.Circle;
    [Toggle(Label = "Show teammates")]          public bool       RadarTeam;
    [Toggle(Label = "Show bomb")]               public bool       RadarBomb  = true;
    [Color(Label = "Enemy dot")]                public Vector4    EnemyDot   = new(1.00f, 0.36f, 0.42f, 1);
    [Color(Label = "Team dot")]                 public Vector4    TeamDot    = new(0.31f, 0.84f, 0.64f, 1);

    // A list the user edits (add, remove, drag to reorder), and a settings
    // class used as a card. Both are saved like any other row.
    [Section("Waypoints", Icon = Icon.Globe)]
    [ListOf(typeof(Waypoint), Max = 20)]
    public List<Waypoint> Points = [new() { Name = "A site", X = 40, Y = 70 }, new() { Name = "B site", X = 80, Y = 20 }];

    [Section("Route", Icon = Icon.Move, Column = 1)]
    public RouteSettings Route = new();

    // Saved in the settings file and configs, never shown.
    [Saved] public List<string> RecentServers = [];

    // ── Misc / Movement ─────────────────────────────────────────────────

    [Page("Movement", Group = "Misc", Icon = Icon.Move)]
    [Section("Bunny hop", Icon = Icon.Move)]
    [Toggle(Label = "Enabled")]                 public bool  BunnyHop       = true;
    [Keybind(Label = "Hold key")]               public Bind  BunnyHopKey    = new(Key.Space);
    [Slider(0, 100, Suffix = "%", Label = "Hit chance")]
                                                public int   BunnyHopChance = 85;
    [Toggle(Label = "Auto strafe")]             public bool  AutoStrafe;
    [Slider(0, 1, Step = 0.05f, Label = "Strafe smoothing")]
                                                public float StrafeSmoothing = 0.5f;

    [Section("Jumps", Icon = Icon.Bolt)]
    [Toggle(Label = "Edge jump")]               public bool EdgeJump;
    [Keybind(Label = "Edge jump key")]          public Bind EdgeJumpKey = new(Key.Mouse3);
    [Toggle(Label = "Duck in air")]             public bool DuckInAir;

    [Section("Indicators", Icon = Icon.Sliders, Column = 1, Collapsed = true)] // starts folded; click the heading
    [Toggle(Label = "Speed")]                   public bool    ShowSpeed  = true;
    [Toggle(Label = "Speed graph")]             public bool    SpeedGraph;
    [Color(Label = "Indicator colour")]         public Vector4 SpeedColor = new(0.71f, 0.66f, 1.00f, 1);

    // ── Misc / Overlay ──────────────────────────────────────────────────

    [Page("Overlay", Group = "Misc", Icon = Icon.Sliders)]
    [Section("Widgets", Icon = Icon.Layers)]
    [Toggle(Label = "Spectator list")]          public bool   SpectatorList = true;
    [TextList(Placeholder = "name", Label = "Friends", Description = "Names you add here are kept in the settings and configs.")]
                                                public List<string> Friends = [];
    [Toggle(Label = "Bomb timer window")]       public bool   BombWindow    = true;
    [Volume(Label = "Sound volume")]            public float  Volume        = 0.8f;

    [Section("About", Icon = Icon.Bolt, Column = 1)]
    [Label(Label = "Version", Accent = true)]   public string Version => "1.4.2";
    [Label(Label = "Menu running for")]         public string Uptime  => (DateTime.Now - Started).ToString(@"hh\:mm\:ss");
    [Button("Send a test notification")]        public void   TestNotification() => LaniakeaMenu.Notify("Hello from the sample menu");

    private static readonly DateTime Started = DateTime.Now;

    // ── Settings / Profile ──────────────────────────────────────────────

    [Page("Profile", Group = "Settings", Icon = Icon.User)]
    [Section("Profile")]
    [Profile]                                   public UserProfile Profile = new();
}


public enum CrosshairStyle { Dot, Cross, Circle }

public enum BoxStyle { Full, Corners, Rounded }

public enum WeaponLabel { Off, Text, Icon }

public enum SnaplineOrigin { Top, Center, Bottom }

public enum Material { Flat, Glow, Metallic, Wireframe }

public enum GlowStyle { Outline, Pulse, Full }

public enum HitSound { Off, Click, Metal, Bell }

public enum RadarShape { Circle, Square }


[Flags]
public enum WeaponClass { None = 0, Pistols = 1, Rifles = 2, SubmachineGuns = 4, Heavy = 8, Snipers = 16 }

[Flags]
public enum PlayerFlags { None = 0, Scoped = 1, Flashed = 2, Defusing = 4, HasBomb = 8, Money = 16, Reloading = 32 }
