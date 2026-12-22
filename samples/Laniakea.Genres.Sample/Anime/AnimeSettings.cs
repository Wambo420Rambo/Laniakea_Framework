using System.Numerics;

namespace Laniakea.Genres.Anime;

// An anime-style action RPG mod menu ("Sakura Dusk" theme). The pages follow the
// game's loop: auto battle and its skill rotation, lock-on, dungeon farming and
// dailies, the party, the gacha (banners, free wishes, pity, auto-wish), the sakura
// overlay, and a profile with a code redeemer. The look comes from colours and
// shapes only: no pictures, no existing characters.
public sealed class AnimeSettings
{
    // ── Combat / Auto battle ────────────────────────────────────────────

    [Page("Auto battle", Group = "Combat", Icon = Icon.Bolt)]
    [Section("Auto battle", Icon = Icon.Bolt, EnableIf = nameof(AutoBattle))]
    [Toggle(Label = "Auto battle", Hotkey = Key.F5)] public bool AutoBattle = true;
    [Dropdown("Balanced", "Aggressive", "Defensive", "Support first")]
                                               public int   Stance;
    [Toggle(Label = "Use ultimate when ready")] public bool AutoUltimate = true;
    [Toggle(Label = "Dodge telegraphed attacks")] public bool AutoDodge = true;
    [Slider(0, 100, Suffix = "%", Label = "Heal below HP")]
                                               public int   HealAt = 45;
    [Slider(0, 1000, Step = 10, Suffix = " ms", Label = "Input delay")]
                                               public int   InputDelay = 120;

    [Section("Skill rotation", Icon = Icon.Sliders, Column = 1)]
    // A list the user reorders by dragging: the rotation's order.
    [ListOf(typeof(Skill), Max = 8, TitleFrom = nameof(Skill.Name), Description = "Used top to bottom by the auto-battler.")]
    public List<Skill> Rotation =
    [
        new() { Name = "Petal Slash", Cooldown = 4 },
        new() { Name = "Moonlit Barrier", Cooldown = 12, OnlyWhenHurt = true },
        new() { Name = "Starfall", Cooldown = 20 },
    ];

    // ── Combat / Targeting ──────────────────────────────────────────────

    [Page("Targeting", Group = "Combat", Icon = Icon.Aim)]
    [Section("Lock-on", Icon = Icon.Crosshair)]
    [Toggle(Label = "Soft lock-on")]           public bool    LockOn = true;
    [Keybind(Label = "Lock key")]              public Bind    LockKey = new(Key.Mouse3, BindMode.Toggle);
    [Dropdown(Label = "Prefer")]               public Prefer  Prefer = Prefer.Boss;
    [Slider(5, 60, Suffix = " m", Label = "Range")] public int LockRange = 25;

    [Section("Enemy info", Icon = Icon.Eye, Column = 1)]
    [Toggle(Label = "Show HP numbers")]        public bool    HpNumbers = true;
    [Toggle(Label = "Show weak element")]      public bool    WeakElement = true;
    [Toggle(Label = "Attack wind-up warning")] public bool    WindUp = true;
    [Color(Label = "Warning colour")]          public Vector4 WarnColor = new(1f, 0.36f, 0.54f, 1);

    // ── Adventure / Farming ─────────────────────────────────────────────

    [Page("Farming", Group = "Adventure", Icon = Icon.Globe)]
    [Tab("Dungeons")]
    [Section("Dungeon runs", Icon = Icon.Globe)]
    [Dropdown("Crystal Grotto", "Lantern Shrine", "Clockwork Tower", "Abyssal Garden")]
                                               public int     Dungeon = 1;
    [Dropdown(Label = "Difficulty")]           public Difficulty Difficulty = Difficulty.Hard;
    [Number(1, 99, Label = "Runs")]            public int     Runs = 10;
    [Toggle(Label = "Auto revive")]            public bool    AutoRevive = true;
    [Toggle(Label = "Stop when bag is full")]  public bool    StopWhenFull = true;
    [Section("Loot", Icon = Icon.Layers, Column = 1)]
    [Dropdown(Label = "Keep rarity")]          public Stars   KeepStars = Stars.Four | Stars.Five;
    [Toggle(Label = "Auto salvage the rest")]  public bool    Salvage = true;
    [Button("Start runs", Label = "Run", Style = ButtonStyle.Accent)]
    public void StartRuns() => LaniakeaMenu.Notify($"Starting {Runs} runs (pretend) ✿", NoticeKind.Success);

    [Tab("Dailies")]
    [Section("Daily quests", Icon = Icon.Bolt)]
    [Toggle(Label = "Auto accept")]            public bool    QuestAccept = true;
    [Toggle(Label = "Auto talk (skip dialogue)")] public bool SkipDialogue = true;
    [Toggle(Label = "Path to objective")]      public bool    QuestPath = true;
    [Color(Label = "Path colour", ShowIf = nameof(QuestPath))]
                                               public Vector4 PathColor = new(0.79f, 0.65f, 1f, 1);
    [Section("Progress", Icon = Icon.Monitor, Column = 1)]
    [Progress(0, 5, Format = "0", Suffix = " / 5")] public int DailiesDone = 3;
    [Progress(0, 100, Suffix = "%")]           public float   BattlePass = 62;
    [Label(Accent = true)]                     public string  Reset => $"{23 - DateTime.Now.Hour} h {59 - DateTime.Now.Minute} min";

    // ── Adventure / Party ───────────────────────────────────────────────

    [Page("Party", Group = "Adventure", Icon = Icon.User)]
    [Section("Party", Icon = Icon.User)]
    [ListOf(typeof(Member), Max = 4, TitleFrom = nameof(Member.Name), Description = "The party the auto-battler watches and revives.")]
    public List<Member> PartyMembers =
    [
        new() { Name = "Aoi", Role = Role.Sword, Level = 72 },
        new() { Name = "Hikari", Role = Role.Healer, Level = 70 },
        new() { Name = "Ren", Role = Role.Mage, Level = 68 },
    ];
    [Section("Party options", Icon = Icon.Gear, Column = 1)]
    [Toggle(Label = "Follow leader")]          public bool FollowLeader = true;
    [Toggle(Label = "Share buffs")]            public bool ShareBuffs = true;
    [Dropdown(Label = "Formation")]            public Formation Formation = Formation.Wedge;
    [Toggle(Label = "Auto switch when KO'd")]  public bool AutoSwitch = true;
    [Toggle(Label = "Revive the healer first")] public bool HealerFirst = true;

    // ── Gacha / Wishes ──────────────────────────────────────────────────

    [Page("Wishes", Group = "Gacha", Icon = Icon.Layers)]
    [Tab("Banners")]
    [Section("Banner", Icon = Icon.Layers)]
    [Dropdown("Starlit Oath", "Moonlit Blossom", "Beginner's Wish", Description = "The banner the auto-wisher pulls on.")]
                                               public int     Banner = 1;
    [Label(Accent = true)]                     public string  RateUp => Banner switch
    {
        0 => "Oathsworn blade",
        1 => "Blossom spirit",
        _ => "Beginner banner",
    };
    [Toggle(Label = "Skip wish animation", Description = "Client-side: skips the animation while auto-wishing.")]
                                               public bool    SkipAnimation = true;
    [Toggle(Label = "Auto-lock new 5★", Description = "Locks any 5★ the puller finds, so it can't be used as upgrade material.")]
                                               public bool    LockFiveStars = true;
    [Button("Wish ×1", Label = "Pull", Style = ButtonStyle.Accent)]
    public void WishOnce() { }
    [Button("Wish ×10", Label = "Pull")]
    public void WishTen() { }

    [Section("Currency", Icon = Icon.Folder, Column = 1)]
    [Number(0, 99999, Label = "Wishes", Description = "The puller's budget; with Free wishes it no longer goes down.")]
                                               public int     Wishes = 24;
    [Number(0, 9_999_999, Label = "Crystals")] public int    Crystals = 1600;
    [Toggle(Label = "Free wishes", Description = "Pulls never use up a wish.")]
                                               public bool    FreeWishes;
    [Toggle(Label = "Auto-convert crystals", ShowIf = "!" + nameof(FreeWishes), Description = "160 crystals buy one wish when the budget runs out.")]
                                               public bool    AutoBuy;
    [Label]                                    public string  LastPull = "Nothing wished yet";

    [Tab("Pity & auto")]
    [Section("Pity", Icon = Icon.Bolt)]
    [Number(0, 89, Label = "Pity counter", Description = "Set it to what the game shows; the puller keeps it in step.")]
                                               public int     Pity = 61;
    [Progress(0, 90, Format = "0", Suffix = " / 90")] public int PityBar => Pity;
    [Label(Accent = true)]                     public string  PityHint => Pity >= 75 ? "Soft pity ✧" : $"{75 - Pity} wishes to soft pity";
    [Toggle(Label = "Next 5★ is guaranteed", Description = "Set after a 50/50 loss; the next 5★ is then the featured one.")]
                                               public bool    Guaranteed;
    [Button("Reset pity and luck", Label = "Reset", Style = ButtonStyle.Danger, Confirm = true)]
    public void ResetGacha() { }

    [Section("Auto wish", Icon = Icon.Sun, Column = 1)]
    [Toggle(Label = "Auto wish", Description = "A real mod would check this in the background; this sample runs it from the button.")]
                                               public bool    AutoWish;
    [Toggle(Label = "Stop after a 5★")]        public bool    StopOnFive = true;
    [Toggle(Label = "Stop if the 50/50 is lost")] public bool StopOnLoss = true;
    [Number(1, 100, Label = "Max wishes")]     public int     WishLimit = 20;
    [Button("Wish until stop", Label = "Auto", Style = ButtonStyle.Accent)]
    public void WishUntilStop() { }

    [Section("Luck", Icon = Icon.Radar, Column = 1)]
    [Label(Format = "0")]                      public int     FiveStars => FiveStarTotal;
    [Label(Format = "0")]                      public int     TotalWishes => WishTotal;
    [Label]                                    public string  Luck => WishTotal == 0 ? "—" : $"{(float)WishTotal / Math.Max(1, FiveStarTotal):0} wishes per 5★";

    // Not rows: the pull buttons keep these two counters, and [Saved] writes
    // them to the settings file without a control.
    [Saved]                                    public int     FiveStarTotal = 7;
    [Saved]                                    public int     WishTotal = 412;

    // ── Style / Effects ─────────────────────────────────────────────────

    [Page("Effects", Group = "Style", Icon = Icon.Sun)]
    [Section("Sakura overlay", Icon = Icon.Sun)]
    [Toggle(Label = "Falling petals", Description = "Drawn by AnimeMenu.cs with the painter: no pictures.")]
                                               public bool    Petals = true;
    [Slider(5, 120, Label = "Petals", EnableIf = nameof(Petals))] public int PetalCount = 40;
    [Slider(0.2f, 3, Step = 0.1f, Format = "0.0x", Label = "Speed", EnableIf = nameof(Petals))] public float PetalSpeed = 1;
    [Color(Label = "Petal colour", EnableIf = nameof(Petals))] public Vector4 PetalColor = new(1f, 0.72f, 0.86f, 0.75f);

    [Section("Combat text", Icon = Icon.Monitor, Column = 1)]
    [Toggle(Label = "Damage numbers")]         public bool    DamageNumbers = true;
    [Toggle(Label = "Show heals")]             public bool    HealNumbers = true;
    [Toggle(Label = "Crit highlight")]         public bool    CritFlash = true;
    [Color(Label = "Crit colour")]             public Vector4 CritColor = new(1f, 0.84f, 0.35f, 1);

    // ── Misc / Account ──────────────────────────────────────────────────

    [Page("Account", Group = "Misc", Icon = Icon.User)]
    [Section("Profile", Icon = Icon.User)]
    [Profile]                                  public UserProfile Profile = new() { Name = "Sora", Tagline = "Asia · main account" };

    [Section("Code redeemer", Icon = Icon.Gear, Column = 1)]
    [Label]                                    public string  Server => "Asia · UID 7241903";
    [Label]                                    public string  DailyReset => $"{23 - DateTime.Now.Hour} h {59 - DateTime.Now.Minute} min";
    [TextList(Placeholder = "redeem code", Label = "Codes", MaxItems = 12)] public List<string> Codes = ["SAKURA2026"];
    [Button("Redeem all", Label = "Codes", Style = ButtonStyle.Success)] public void Redeem() => LaniakeaMenu.Notify(
        Codes.Count == 0 ? "Add a code first" : $"Redeeming {Codes.Count} codes (pretend)", NoticeKind.Success);
}

/// <summary>One skill in the rotation.</summary>
public sealed class Skill
{
    [Text]                                     public string Name = "New skill";
    [Slider(0, 60, Suffix = " s")]             public float  Cooldown = 5;
    [Toggle(Label = "Only when hurt")]         public bool   OnlyWhenHurt;
    [Keybind]                                  public Bind   Key = new(Laniakea.Key.None, BindMode.Off);
}

/// <summary>One party member.</summary>
public sealed class Member
{
    [Text]                                     public string Name = "Member";
    [Dropdown]                                 public Role   Role = Role.Sword;
    [Number(1, 90)]                            public int    Level = 1;
}

public enum Prefer { Closest, Boss, LowestHp, Elite }
public enum Difficulty { Normal, Hard, Nightmare, Abyss }
public enum Role { Sword, Lancer, Mage, Healer, Archer }
public enum Formation { Line, Wedge, Circle }
[Flags] public enum Stars { None = 0, Three = 1, Four = 2, Five = 4 }
