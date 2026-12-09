using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Genres.Shooter;

/// <summary>Starts the shooter menu: attribute pages, a scoreboard code page, a kill feed HUD, an FOV preview.</summary>
public static class ShooterMenu
{
    private sealed record Player(string Name, string Team, int Kills, int Deaths, int Ping)
    {
        public string KdText { get; } = $"{Kills}/{Deaths}";
        public string PingText { get; } = Ping + " ms";
    }

    public static int Run()
    {
        var settings = new ShooterSettings();
        using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "Arctic Ops",
            DataDirectory = "data/shooter", // each example keeps its own settings and configs
            // Spelled out, so the sample doesn't depend on Laniakea UI's defaults.
            MenuKey = Key.Insert,   // show / hide
            PanicKey = Key.End,     // close the whole app at once
            AutoSave = true,        // keep changes without a Save button
            ConfigsPage = true,     // save / load / share configs
            ThemePage = true,       // accent, opacity, the theme list
            ThemesFolder = "themes",
            Theme = GenreThemes.Arctic,
            ExtraThemes = GenreThemes.All,
            // Draws on the overlay every frame: the aim assist's FOV circle in the middle of the screen.
            OnDraw = draw =>
            {
                if (!settings.AimEnabled || !settings.FovCircle) return;
                var radius = settings.RifleFov / 90f * draw.Target.W / 2f; // degrees to pixels, roughly
                draw.Circle(draw.Target.Center, radius, draw.Theme.AccentLine, 1.5f);
            },
        });

        // A button whose method is empty: the menu answers it here with menu.Set,
        // which saves the change, sends it to a bridge and shows up in Changed.
        menu.ButtonPressed += press =>
        {
            if (press.Name != nameof(ShooterSettings.AllOff)) return;
            menu.Set(s => { s.AimEnabled = s.Trigger = s.Rcs = s.Boxes = s.Skeleton = s.Chams = false; });
            LaniakeaMenu.Notify("Every feature is off");
            press.Handled = true;
        };

        AddScoreboard(menu);
        AddKillFeed(menu);
        menu.Run();
        return 0;
    }

    // A code page: a sortable table, a right-click menu and a confirm dialog.
    private static void AddScoreboard(LaniakeaApp<ShooterSettings> menu)
    {
        List<Player> players =
        [
            new("Nova", "CT", 18, 9, 22), new("Kestrel", "CT", 11, 12, 41), new("Halcyon", "CT", 7, 14, 63),
            new("Rook", "T", 21, 8, 18), new("Vex", "T", 15, 13, 87), new("Juniper", "T", 4, 16, 120),
        ];
        var columns = new[]
        {
            new TableColumn<Player>("Player", p => p.Name),
            new TableColumn<Player>("Team", p => p.Team) { Width = 60 },
            new TableColumn<Player>("K/D", p => p.KdText) { Width = 70, SortBy = p => p.Kills, AlignRight = true },
            new TableColumn<Player>("Ping", p => p.PingText) { Width = 80, SortBy = p => p.Ping, AlignRight = true },
        };
        string[] actions = ["Copy name", "Add to friends", "Report"];
        var selected = -1;

        menu.Pages.Add("Scoreboard", ui =>
        {
            ui.Text("Right-click a row for actions. Click a column to sort.", TextStyle.Caption);
            ui.Table("score", players, columns, ref selected, visibleRows: 6);
            switch (ui.ContextMenu("player", actions))
            {
                case 0 when selected >= 0: Clipboard.SetText(players[selected].Name); break;
                case 1 when selected >= 0:
                    var friend = players[selected].Name;
                    menu.Set(s => s.Friends.Add(friend));
                    LaniakeaMenu.Notify($"{friend} added to friends", NoticeKind.Success);
                    break;
                case 2 when selected >= 0:
                    var name = players[selected].Name;
                    menu.Confirm("Report player?", $"{name} gets a pretend report.", () => LaniakeaMenu.Notify($"Reported {name}"), yes: "Report");
                    break;
            }
        }, Icon.User, "Misc");
    }

    // A HUD panel that stays up with the menu closed: a pretend kill feed.
    private static void AddKillFeed(LaniakeaApp<ShooterSettings> menu)
    {
        string[] lines = ["Rook ▸ Halcyon (head)", "Nova ▸ Juniper", "Vex ▸ Kestrel (wallbang)", "Nova ▸ Vex (head)"];
        var panel = menu.Panels.Add("Kill feed", ui =>
        {
            var shown = (int)(Environment.TickCount64 / 2500 % lines.Length);
            for (var i = 0; i < 3; i++)
                ui.Text(lines[(shown + i) % lines.Length], i == 0 ? TextStyle.Body : TextStyle.Caption, i == 0 ? ui.Theme.Accent : null);
        }, position: new Vector2(40, 40), size: new Vector2(240, 110));
        panel.ShowsWhenClosed = true;
        panel.Closable = true;
        // The toggle on the Utility page and the panel's ✕ stay in step.
        panel.Closed = () => menu.Set(s => s.KillFeed = false);
        menu.Watch(s => s.KillFeed, on => panel.Visible = on);
        panel.Visible = menu.Settings.KillFeed;
    }
}
