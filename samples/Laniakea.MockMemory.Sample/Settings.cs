using System.Numerics;
using Laniakea;

namespace MockMemory;

// The menu. Each toggle switches one GameHook method on or off (see Program.cs):
//   Esp        -> GameHook.Esp(draw)        every overlay frame
//   Aimbot     -> GameHook.Aimbot()         every hook tick
//   Immortality -> GameHook.Immortality()        ...
// Labels at the top read GameHook's numbers, so you see the mock calls happen.
public sealed class Settings
{
    // ── Hook ────────────────────────────────────────────────────────────

    [Page("Hook", Group = "Setup", Icon = Icon.Power)]
    [Section("Process", Icon = Icon.Power)]
    [Text(Placeholder = "game.exe", Label = "Process name")] public string ProcessName = "NightfallArena.exe";
    [Label(Accent = true)]                     public string Status => GameHook.Instance?.Status ?? "Not started";
    [Button("Attach (simulated)", Label = "Attach")] public void Attach() => GameHook.Instance?.Attach(ProcessName);
    [Button("Detach", Label = "Detach")]       public void Detach() => GameHook.Instance?.Detach();
    [Toggle(Label = "Attach on start")]        public bool AttachOnStart = true;

    [Section("Calls", Icon = Icon.Monitor, Column = 1)]
    [Label(Label = "Reads")]                   public string Reads => (GameHook.Instance?.Memory.Reads ?? 0).ToString("N0");
    [Label(Label = "Writes")]                  public string Writes => (GameHook.Instance?.Memory.Writes ?? 0).ToString("N0");
    [Slider(10, 144, Suffix = " /s", Label = "Hook tick rate")] public int TickRate = 60;
    [Toggle(Label = "Log feature changes")]    public bool LogChanges = true;

    // ── Visuals ─────────────────────────────────────────────────────────

    [Page("ESP", Group = "Features", Icon = Icon.Eye)]
    [Section("ESP", Icon = Icon.Eye, EnableIf = nameof(Esp))]
    [Toggle(Label = "ESP", Hotkey = Key.F1)]   public bool    Esp = true;
    [Toggle(Label = "Boxes")]                  public bool    EspBoxes = true;
    [Toggle(Label = "Names")]                  public bool    EspNames = true;
    [Toggle(Label = "Health bars")]            public bool    EspHealth = true;
    [Toggle(Label = "Snaplines")]              public bool    EspLines;
    [Toggle(Label = "Teammates")]              public bool    EspTeam;
    [Toggle(Label = "Only visible")]           public bool    EspVisibleOnly;

    [Section("Colours", Icon = Icon.Palette, Column = 1)]
    [Color(Label = "Enemy")]                   public Vector4 EnemyColor  = new(1.00f, 0.36f, 0.42f, 1);
    [Color(Label = "Enemy (hidden)")]          public Vector4 HiddenColor = new(1.00f, 0.36f, 0.42f, 0.4f);
    [Color(Label = "Teammate")]                public Vector4 TeamColor   = new(0.31f, 0.84f, 0.64f, 1);
    [Slider(20, 120, Suffix = " px", Label = "Box height")] public int BoxHeight = 64;

    // ── Aim ─────────────────────────────────────────────────────────────

    [Page("Aim", Group = "Features", Icon = Icon.Aim)]
    [Section("Aimbot", Icon = Icon.Aim, EnableIf = nameof(Aimbot))]
    [Toggle(Label = "Aimbot", Hotkey = Key.F2)] public bool Aimbot;
    [Keybind(Label = "Aim key")]               public Bind  AimKey = new(Key.Mouse5, BindMode.Always);
    [Slider(0.01f, 0.5f, Step = 0.01f, Format = "0.00", Label = "Reach (screen share)")] public float AimReach = 0.2f;
    [Slider(0.02f, 1, Step = 0.02f, Format = "0.00", Label = "Smoothing")] public float AimSmooth = 0.15f;
    [Toggle(Label = "Draw reach circle")]      public bool  DrawReach = true;

    [Section("Weapon", Icon = Icon.Crosshair, Column = 1)]
    [Toggle(Label = "No recoil")]              public bool NoRecoil;
    [Toggle(Label = "Infinite ammo")]          public bool InfiniteAmmo;
    [Label(Label = "Ammo (read)")]             public string Ammo => GameHook.Instance?.LastAmmo.ToString() ?? "-";

    // ── Player ──────────────────────────────────────────────────────────

    [Page("Player", Group = "Features", Icon = Icon.User)]
    [Section("Player", Icon = Icon.User)]
    [Toggle(Label = "Immortality", Hotkey = Key.F3)] public bool Immortality;
    [Toggle(Label = "Speed hack")]             public bool  SpeedHack;
    [Slider(1, 4, Step = 0.25f, Format = "0.00x", Label = "Speed", ShowIf = nameof(SpeedHack))] public float Speed = 2;

    [Section("Live", Icon = Icon.Monitor, Column = 1)]
    [Progress(0, 100, Format = "0", Suffix = " HP")] public float Health => GameHook.Instance?.LastHealth ?? 0f;
    [Label(Label = "Players found")]           public string PlayersFound => GameHook.Instance?.LastPlayerCount.ToString() ?? "-";
}
