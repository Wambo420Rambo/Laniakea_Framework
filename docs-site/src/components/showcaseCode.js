// The C# that builds each page of the Showcase menu, shown under the live menu.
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
[Progress(0, 100, Suffix = "%")]   public float  Progress;
[Label]                            public string Label = "Running";
[Label(Accent = true, Format = "0° field of view")]
                                   public float  AccentLabel = 42;
[Separator("Sound")]
[Volume(Description = "[Volume] also sets Sound.Master")]
                                   public float  Volume = 0.8f;
[Separator]
[Label]                            public string Version = "1.0.0";

[Section("Buttons", Column = 1, Icon = Icon.Power)]
[Button("Run")]                                  public void Plain()   => LaniakeaMenu.Notify("Plain button");
[Button("Save", Style = ButtonStyle.Accent)]     public void Accent()  => LaniakeaMenu.Notify("Saved", NoticeKind.Success);
[Button("Heal", Style = ButtonStyle.Success)]    public void Success() => LaniakeaMenu.Notify("Healed", NoticeKind.Success);
[Button("Wipe", Style = ButtonStyle.Danger, Confirm = true)]           // click twice
                                                 public void Wipe()    => LaniakeaMenu.Notify("Everything wiped", NoticeKind.Error);`,

  Layout: r`[Page("Layout", Group = "Layout", Icon = Icon.Layers)]
[Tab("General")]
[Section("Conditions", Icon = Icon.Layers)]
[Toggle]                                    public bool  ShowAdvanced;
[Slider(1, 6, ShowIf = nameof(ShowAdvanced))]
                                            public float AdvancedValue = 2;  // hidden while off
[Toggle]                                    public bool  MasterSwitch = true;
[Toggle(EnableIf = nameof(MasterSwitch))]   public bool  NeedsMaster;        // locked while off

[Section("Options cog", Column = 1, Icon = Icon.Cog)]
[Toggle(Label = "ESP")]                     public bool    Esp = true;
[Color(OptionsOf = nameof(Esp))]            public Vector4 BoxColour = new(0.31f, 0.84f, 0.64f, 1f);
[Slider(1, 6, OptionsOf = nameof(Esp))]     public float   Thickness = 2;    // behind the ⚙

[Tab("Advanced")]
[Section("Folded card", Collapsed = true)]  // starts folded
[Toggle(Label = "Hidden until opened")]     public bool  Hidden;

[Section("Right column", Column = 1)]
[Label(Label = "Column = 1")]               public string Note = "this card";
[Separator("Advanced")]
[Toggle(Label = "After a separator")]       public bool   After = true;`,

  'Aim point': r`[Page("Aim point", Group = "Composites", Icon = Icon.Aim)]
[Section("Aim point", Icon = Icon.Aim)]
[ZonePicker]
public Zone AimPoint = Zone.Head;

// Offer only some parts:
// [ZonePicker(Zones = [Zone.Head, Zone.Chest, Zone.Arms, Zone.Legs])]`,

  Waypoints: r`[Page("Waypoints", Group = "Composites", Icon = Icon.Globe)]
[Section("Waypoints", Icon = Icon.Globe)]
[ListOf(typeof(Waypoint))]
public List<Waypoint> Points = [];

public class Waypoint
{
    [Text]            public string Name = "New point";   // used as the item's title
    [Number(0, 200)]  public int    X;
    [Number(0, 90)]   public int    Y;
}`,

  'Panels & HUD': r`using var menu = LaniakeaMenu.Create(new Settings(), options);

// A panel on the overlay. Drag it by its title; it can stay while the menu is closed.
var radar = menu.Panels.Add("Radar", ui => DrawRadar(ui), new(20, 200), new(170, 170));
radar.ShowsWhenClosed = true;
radar.Visible = settings.Radar;

// Notices in the corner.
LaniakeaMenu.Notify("Game connected");                                   // Info
LaniakeaMenu.Notify("Config saved", NoticeKind.Success);
LaniakeaMenu.Notify("Could not write the file", NoticeKind.Error);       // shown even if notices are off

// The watermark (name, FPS, time) is a switch on the built-in Theme page.
menu.Start();`,

  Icons: r`// Any page or section can take an icon.
[Page("Visuals", Group = "Combat", Icon = Icon.Eye)]
[Section("Radar", Icon = Icon.Radar)]
[Toggle] public bool Radar = true;

// Click an icon above to copy its name, for example Icon.Crosshair.`,

  Profile: r`[Page("Profile", Group = "Settings", Icon = Icon.User)]
[Section("Profile", Icon = Icon.User)]
[Profile]
public UserProfile Profile = new() { Name = "operator", Tagline = "local · session" };

// The name, tagline and picture also show in the card at the bottom of the sidebar.
// Without a Picture the card shows the initials.`,

  Theme: r`// The Theme page is built in (LaniakeaOptions.ThemePage = true):
// the looks Midnight, Graphite, Obsidian and Rose plus an accent picker.
// Start the app with a look of your own:
var options = new LaniakeaOptions
{
    Title = "MY MENU",
    Theme = Themes.Dark.WithAccent(new(0.36f, 0.55f, 1f, 1f)),
};`,

  Configs: r`// The Configs page is built in (LaniakeaOptions.ConfigsPage = true):
// save, load, delete, ★ load at start, and CFG1 share codes.
var options = new LaniakeaOptions
{
    ConfigsFolder = "configs",
};

// Keep a member out of share codes:
[NotShared] public string LicenceKey = "";`,
};

export default code;
