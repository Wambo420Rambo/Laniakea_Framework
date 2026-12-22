using System.Numerics;

namespace Laniakea.Genres.Racing;

// An arcade street racing mod menu ("Neon Drift" theme). The pages are what a
// trainer would offer: engine and handling overrides, handling aids, race and AI
// controls, a ghost/rival tracker, a HUD and a time-of-day override.
// UI only: the fields are what a mod would read.
public sealed class RacingSettings
{
    // ── Car / Vehicle ───────────────────────────────────────────────────

    [Page("Vehicle", Group = "Car", Icon = Icon.Gear)]
    [Tab("Engine")]
    [Section("Engine", Icon = Icon.Bolt, EnableIf = nameof(EngineOverride))]
    [Toggle(Label = "Engine override")]                    public bool EngineOverride = true;
    [Slider(50, 300, Suffix = "%", Label = "Power")]       public int  Power = 130;
    [Slider(50, 300, Suffix = "%", Label = "Torque")]      public int  Torque = 120;
    [Slider(4000, 12000, Step = 250, Suffix = " rpm", Label = "Rev limit")] public int RevLimit = 9000;
    [Toggle(Label = "No engine damage")]                   public bool NoEngineDamage = true;
    [Toggle(Label = "Instant gear shifts")]                public bool InstantShifts = true;
    [Slider(0, 200, Suffix = " ms", Label = "Shift time", ShowIf = "!" + nameof(InstantShifts))] public int ShiftTime = 60;

    [Section("Launch & fuel", Icon = Icon.Sun, Column = 1)]
    [Toggle(Label = "Perfect launch")]                     public bool PerfectLaunch = true;
    [Slider(0, 100, Suffix = "%", Label = "Launch grip")]  public int  LaunchGrip = 80;
    [Toggle(Label = "Infinite fuel")]                      public bool InfiniteFuel;
    [Dropdown(Label = "Fuel mix", Description = "Forced by the engine override.")] public Fuel Fuel = Fuel.Race;

    [Tab("Handling")]
    [Section("Grip", Icon = Icon.Sliders, EnableIf = nameof(HandlingOverride))]
    [Toggle(Label = "Handling override")]                  public bool HandlingOverride = true;
    [Slider(50, 200, Suffix = "%", Label = "Grip")]        public int  Grip = 130;
    [Slider(50, 200, Suffix = "%", Label = "Steering lock")] public int Steering = 110;
    [Slider(50, 200, Suffix = "%", Label = "Downforce")]   public int  Downforce = 120;
    [Dropdown(Label = "Tyre compound", Description = "Forced on the car while the override is on.")] public Tyre Tyres = Tyre.Sport;
    [Toggle(Label = "No spin-out")]                        public bool NoSpin = true;

    [Section("Brakes & collision", Icon = Icon.Shield, Column = 1)]
    [Slider(50, 200, Suffix = "%", Label = "Brake force")] public int  BrakeForce = 120;
    [Toggle(Label = "No collision")]                       public bool NoCollision;
    [Toggle(Label = "No damage")]                          public bool NoDamage = true;
    [Keybind(Label = "Respawn key")]                       public Bind RespawnKey = new(Key.R, BindMode.Hold);
    [Toggle(Label = "Auto respawn when stuck")]            public bool AutoRespawn;

    [Tab("Paint")]
    [Section("Paint", Icon = Icon.Palette)]
    [Color(Label = "Body")]                                public Vector4 Body = new(0.07f, 0.05f, 0.16f, 1);
    [Color(Label = "Stripes")]                             public Vector4 Stripes = new(1f, 0.18f, 0.77f, 1);
    [Color(Label = "Underglow")]                           public Vector4 Underglow = new(0.18f, 0.95f, 0.88f, 1);
    [Toggle(Label = "Underglow pulses")]                   public bool GlowPulse = true;

    [Section("Plate", Icon = Icon.Layers, Column = 1)]
    [Text(Placeholder = "plate text", MaxLength = 8, Label = "Number plate")] public string Plate = "N30NDR1F";
    [Dropdown(Label = "Rims")]                             public Rims Rims = Rims.Spoke;

    // ── Driving / Assists ───────────────────────────────────────────────

    [Page("Assists", Group = "Driving", Icon = Icon.Move)]
    [Section("Nitro", Icon = Icon.Bolt, EnableIf = nameof(Nitro))]
    [Toggle(Label = "Nitro", Hotkey = Key.F3)]             public bool Nitro = true;
    [Keybind(Label = "Nitro key")]                         public Bind NitroKey = new(Key.LeftShift, BindMode.Hold);
    [Toggle(Label = "Infinite nitro")]                     public bool InfiniteNitro;
    [Slider(0.5f, 3, Step = 0.1f, Format = "0.0x", Label = "Strength")] public float NitroStrength = 1.4f;

    [Section("Handling aids", Icon = Icon.Shield)]
    [Toggle(Label = "Traction control", Description = "Forced on, whatever the car's setup says.")]
                                               public bool Traction = true;
    [Toggle(Label = "ABS", Description = "Forced on, whatever the car's setup says.")]
                                               public bool Abs = true;
    [Toggle(Label = "Stability control")]      public bool Stability;
    [Toggle(Label = "Drift assist")]           public bool DriftAssist = true;
    [Slider(0, 100, Suffix = "%", Label = "Drift angle help", ShowIf = nameof(DriftAssist))] public int DriftHelp = 40;

    [Section("Race helpers", Icon = Icon.Globe, Column = 1)]
    [Toggle(Label = "Racing line")]                        public bool RacingLine = true;
    [Color(Label = "Line colour", ShowIf = nameof(RacingLine))] public Vector4 LineColor = new(0.18f, 0.95f, 0.88f, 0.8f);
    [Toggle(Label = "Show shortcuts")]                     public bool Shortcuts;
    [Toggle(Label = "Skip countdown")]                     public bool SkipCountdown = true;

    // ── Driving / Race control ──────────────────────────────────────────

    [Page("Race", Group = "Driving", Icon = Icon.Globe)]
    [Section("Opponents", Icon = Icon.User)]
    [Toggle(Label = "Freeze rivals")]                      public bool FreezeRivals;
    [Slider(50, 150, Suffix = "%", Label = "AI speed")]    public int  AiSpeed = 100;
    [Toggle(Label = "Rubber-band off")]                    public bool NoRubberBand;
    [Toggle(Label = "No disqualification")]                public bool NoDsq = true;

    [Section("Session", Icon = Icon.Shield, Column = 1)]
    [Toggle(Label = "Freeze race timer")]                  public bool FreezeTimer;
    [Number(1, 30, Label = "Checkpoint")]                  public int  Checkpoint = 1;
    [Button("Teleport", Label = "Checkpoint")]             public void TeleportCheckpoint() => LaniakeaMenu.Notify($"Teleported to checkpoint {Checkpoint} (pretend)");
    [Button("Teleport to finish", Style = ButtonStyle.Accent)] public void TeleportFinish() => LaniakeaMenu.Notify("Teleported to the finish (pretend)", NoticeKind.Success);

    [Section("Ghost & rivals", Icon = Icon.Eye)]
    [Toggle(Label = "Show ghost")]                         public bool Ghost = true;
    [Dropdown(Label = "Race against", OptionsOf = nameof(Ghost))] public GhostOf GhostOf = GhostOf.PersonalBest;
    [Slider(10, 100, Suffix = "%", Label = "Opacity", OptionsOf = nameof(Ghost))] public int GhostOpacity = 45;
    [TextList(Placeholder = "driver tag", Label = "Rivals", Description = "Tracked across sessions; a notice when one comes online.")]
                                               public List<string> Rivals = ["VAPOR", "KRAKEN", "Midnight_7"];
    [Toggle(Label = "Notify when a rival is online")]      public bool RivalNotify = true;

    // ── HUD ─────────────────────────────────────────────────────────────

    [Page("HUD", Group = "Display", Icon = Icon.Monitor)]
    [Section("Speedometer", Icon = Icon.Monitor)]
    [Toggle(Label = "Speed panel")]                        public bool SpeedPanel = true;
    [Dropdown(Label = "Unit")]                             public Unit Unit = Unit.Kmh;
    [Toggle(Label = "Show RPM bar")]                       public bool RpmBar = true;

    [Section("Race info", Icon = Icon.Layers, Column = 1)]
    [Toggle(Label = "Lap delta")]                          public bool LapDelta = true;
    [Toggle(Label = "Position tower")]                     public bool Tower = true;

    [Section("Environment", Icon = Icon.Sun, Column = 1)]
    [Toggle(Label = "Override time of day")]               public bool TimeOverride;
    [Time(Label = "Time of day", ShowIf = nameof(TimeOverride))] public TimeOnly TimeOfDay = new(22, 0);
}

public enum Fuel { Street, Race, Methanol }
public enum Tyre { Eco, Sport, Semislick, Slick, Drift }
public enum Rims { Spoke, Mesh, Turbine, Deep }
public enum GhostOf { PersonalBest, FriendBest, WorldRecord }
public enum Unit { Kmh, Mph }
