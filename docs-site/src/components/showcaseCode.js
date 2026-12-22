// The C# that builds each page of the Showcase menu, shown under the live menu.
// tests/docs-snippets.ps1 compiles all of it as one settings class plus one
// Program.cs, so keep member names unique across the pages.
const r = String.raw;

const code = {
  Basics: r`[Page("Basics", Group = "Controls", Icon = Icon.Sliders)]
[Section("Values", Icon = Icon.Sliders)]
[Toggle(Hotkey = Key.F1)]           public bool    Toggle = true;
[Slider(0, 180, Format = "0°")]     public float   Slider = 42;
[Slider(0, 300, Step = 5, Suffix = " m")]
                                    public Vector2 RangeSlider = new(10, 120);  // Vector2: two handles
[Number(1, 20)]                     public int     Number = 3;

[Section("Choices", Column = 1, Icon = Icon.Layers)]
[Dropdown("Closest enemy", "Lowest health", "Crosshair")]
                                    public int     Dropdown;
[Dropdown]                          public Bone    EnumDropdown = Bone.Neck;
[Dropdown]                          public State   FlagsDropdown = State.Scoped | State.Flashed;

public enum Bone { Head, Neck, Chest, Pelvis }

[Flags]
public enum State { None = 0, Scoped = 1, Flashed = 2, Reloading = 4, Airborne = 8 }`,

  Input: r`[Page("Input", Group = "Controls", Icon = Icon.Bolt)]
[Section("Keys and colours", Icon = Icon.Bolt)]
[Keybind]                 public Bind     Keybind = new(Key.Mouse5, BindMode.Hold);
[Color]                   public Vector4  Colour = new(1f, 0.36f, 0.42f, 1f);
[Date]                    public DateOnly Date = new(2026, 12, 24);
[Time]                    public TimeOnly Time = new(20, 30);

[Section("Text", Column = 1, Icon = Icon.User)]
[Text(Placeholder = "Your name")]
                          public string   Text = "operator";
[Text(Lines = 4, Placeholder = "Notes…", Label = "Text area")]
                          public string   Notes = "";
[TextList(Placeholder = "Add a tag, Enter")]
                          public List<string> TextList = ["sniper", "night"];`,

  Display: r`[Page("Display", Group = "Controls", Icon = Icon.Monitor)]
[Section("Read-only", Icon = Icon.Monitor)]
[Progress(0, 100, Suffix = "%")]   public float  Progress;                              // your code sets it
[Label]                            public string Label => Toggle ? "Running" : "Stopped"; // Toggle: Basics page
[Label(Accent = true, Format = "0° field of view")]
                                   public float  AccentLabel => Slider;                  // Slider: Basics page
[Separator("Sound")]
[Volume(Description = "[Volume] also sets Sound.Master")]
                                   public float  Volume = 0.8f;
[Separator]
[Label]                            public string Version = "1.0.0";

[Section("Buttons", Column = 1, Icon = Icon.Power)]
[Button("Run", Label = "Plain")]
public void Run()  => LaniakeaMenu.Notify("Plain button");
[Button("Save", Label = "Accent", Style = ButtonStyle.Accent)]
public void Save() => LaniakeaMenu.Notify("Saved", NoticeKind.Success);
[Button("Heal", Label = "Success", Style = ButtonStyle.Success)]
public void Heal() => LaniakeaMenu.Notify("Healed", NoticeKind.Success);
[Button("Wipe", Label = "Danger, confirm", Style = ButtonStyle.Danger, Confirm = true)]  // click twice
public void Wipe() => LaniakeaMenu.Notify("Everything wiped", NoticeKind.Error);`,

  'Rows & cards': r`[Page("Rows & cards", Group = "Layout", Icon = Icon.Layers)]
[Tab("Rows")]
[Section("Hide or lock a row", Icon = Icon.Layers)]
[Toggle]                                    public bool  ShowExtraRow;
[Slider(1, 6, ShowIf = nameof(ShowExtraRow))]
                                            public float ExtraRow = 2;    // hidden while ShowExtraRow is off
[Toggle]                                    public bool  UnlockRowBelow;
[Toggle(EnableIf = nameof(UnlockRowBelow))] public bool  LockedRow;       // greyed out while UnlockRowBelow is off

[Section("Rows behind a gear", Column = 1, Icon = Icon.Gear)]
[Toggle(Label = "ESP")]                     public bool    Esp = true;
[Color(OptionsOf = nameof(Esp))]            public Vector4 BoxColour = new(0.31f, 0.84f, 0.64f, 1f);
[Slider(1, 6, OptionsOf = nameof(Esp))]     public float   Thickness = 2;    // behind ESP's gear

[Tab("Cards")]
[Section("Folded card", Icon = Icon.Layers, Collapsed = true)]  // starts folded
[Toggle]                                    public bool   RowInTheFoldedCard;

[Section("Second column", Column = 1, Icon = Icon.Sliders)]
[Label]                                     public string ThisCard = "Column = 1";
[Separator("Separator")]
[Toggle]                                    public bool   RowBelowIt = true;`,

  'Aim point': r`[Page("Aim point", Group = "Composites", Icon = Icon.Aim)]
[Section("Aim point", Icon = Icon.Aim)]
[ZonePicker]
public Zone AimPoint = Zone.Head;

// Offer only some parts:
// [ZonePicker(Zones = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs])]`,

  Waypoints: r`[Page("Waypoints", Group = "Composites", Icon = Icon.Globe)]
[Section("Waypoints", Icon = Icon.Globe)]
[ListOf(typeof(Waypoint))]
public List<Waypoint> Points =
[
    new() { Name = "Spawn", X = 12, Y = 40 },
    new() { Name = "Bridge", X = 80, Y = 22 },
    new() { Name = "Tower", X = 140, Y = 65 },
];

public class Waypoint
{
    [Text]            public string Name = "New point";   // used as the item's title
    [Number(0, 200)]  public int    X;
    [Number(0, 90)]   public int    Y;
}`,

  'Panels & HUD': r`// Program.cs
var settings = new Settings();
using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions { Watermark = true });

// A panel on the overlay. Drag it by its title; it can stay while the menu is closed.
var radar = menu.Panels.Add("Radar", ui => ui.Text("Draw your radar here"), new(20, 200), new(170, 170));
radar.ShowsWhenClosed = true;
menu.Loaded += () => radar.Visible = settings.Radar;           // Radar: a [Toggle] in Settings
menu.Watch(s => s.Radar, on => radar.Visible = on);

// Notices in the corner.
LaniakeaMenu.Notify("Game connected");                                   // Info
LaniakeaMenu.Notify("Config saved", NoticeKind.Success);
LaniakeaMenu.Notify("Could not write the file", NoticeKind.Error);       // shown even if notices are off

// Watermark = true above shows the title, FPS and time.
menu.Run();`,

  Icons: r`// Any page or section can take an icon.
[Page("Visuals", Group = "Combat", Icon = Icon.Eye)]
[Section("Radar", Icon = Icon.Radar)]
[Toggle] public bool Radar = true;   // also the switch on the Panels & HUD page

// Click an icon above to copy its name, for example Icon.Crosshair.`,

  Profile: r`[Page("Profile", Group = "Settings", Icon = Icon.User)]
[Section("Profile", Icon = Icon.User)]
[Profile]
public UserProfile Profile = new() { Name = "operator", Tagline = "local · session" };

// The name, tagline and picture also show in the card at the bottom of the sidebar.`,

  Theme: r`// The Theme page is built in (LaniakeaOptions.ThemePage = true):
// the looks Midnight, Graphite, Obsidian and Rose plus an accent picker.
// Start the app with a look of your own:
var options = new LaniakeaOptions
{
    Title = "MY MENU",
    ThemePage = true,
    Theme = Themes.Dark.WithAccent(new(0.36f, 0.55f, 1f, 1f)),
};`,

  Configs: r`// The Configs page is built in (LaniakeaOptions.ConfigsPage = true):
// save, load, delete, ★ load at start, and CFG1 share codes.
var options = new LaniakeaOptions
{
    ConfigsPage = true,
    ConfigsFolder = "configs",
};

// In Settings.cs: saved, but never part of a share code.
[Text, NotShared] public string LogFolder = "";`,
};

export default code;
