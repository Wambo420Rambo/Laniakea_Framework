using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Genres.Anime;

/// <summary>
/// Starts the anime RPG menu. The "anime" look is the Sakura Dusk theme (GenreThemes.cs)
/// plus falling petals drawn with the painter: ellipses in the theme's pink, no image files.
/// The gacha page is wired to real pretend pulls in this file: the buttons move pity,
/// the wallet and the wish history, through menu.Set.
/// </summary>
public static class AnimeMenu
{
    private static readonly string[] Banners = ["Starlit Oath", "Moonlit Blossom", "Beginner's Wish"];

    private sealed record Wish(string Banner, string Result, int Pity, string When);

    public static int Run()
    {
        var settings = new AnimeSettings();
        using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "Sakura Dusk",
            DataDirectory = "data/anime", // each example keeps its own settings and configs
            // Spelled out, so the sample doesn't depend on Laniakea UI's defaults.
            MenuKey = Key.Insert,   // show / hide
            PanicKey = Key.End,     // close the whole app at once
            AutoSave = true,        // keep changes without a Save button
            ConfigsPage = true,     // save / load / share configs
            ThemePage = true,       // accent, opacity, the theme list
            ThemesFolder = "themes",
            Theme = GenreThemes.SakuraDusk,
            ExtraThemes = GenreThemes.All,
            OnDraw = draw => { if (settings.Petals) DrawPetals(draw, settings); },
        });

        AddPartyStatus(menu);
        var history = AddWishHistory(menu);
        WireGacha(menu, history);

        menu.Watch(s => s.AutoBattle, on => LaniakeaMenu.Notify(on ? "Auto battle on ♪" : "Auto battle off"));
        menu.Run();
        return 0;
    }

    // ── Gacha ───────────────────────────────────────────────────────────

    // The four buttons of the Wishes page are empty methods on AnimeSettings;
    // the menu answers them here, so every change goes through menu.Set and is
    // saved and undoable.
    private static void WireGacha(LaniakeaApp<AnimeSettings> menu, List<Wish> history)
    {
        menu.ButtonPressed += press =>
        {
            switch (press.Name)
            {
                case nameof(AnimeSettings.WishOnce):
                    menu.Set(s => LaniakeaMenu.Notify(Pull(s, 1, history)));
                    press.Handled = true;
                    break;
                case nameof(AnimeSettings.WishTen):
                    menu.Set(s => LaniakeaMenu.Notify(Pull(s, 10, history)));
                    press.Handled = true;
                    break;
                case nameof(AnimeSettings.WishUntilStop):
                    menu.Set(s => LaniakeaMenu.Notify(WishUntilStop(s, history)));
                    press.Handled = true;
                    break;
                case nameof(AnimeSettings.ResetGacha):
                    menu.Set(s =>
                    {
                        s.Pity = 0;
                        s.Guaranteed = false;
                        s.FiveStarTotal = 0;
                        s.WishTotal = 0;
                        s.LastPull = "Counters reset";
                    });
                    LaniakeaMenu.Notify("Wish counters reset");
                    press.Handled = true;
                    break;
            }
        };
    }

    // One wish: pity goes up, a 5-star at 90 resets it and rolls the 50/50.
    private static string Pull(AnimeSettings settings, int count, List<Wish> history)
    {
        if (!settings.FreeWishes)
        {
            if (settings.Wishes < count && settings.AutoBuy)
            {
                var bought = Math.Min(count - settings.Wishes, settings.Crystals / 160);
                settings.Wishes += bought;
                settings.Crystals -= bought * 160;
            }
            if (settings.Wishes < count)
                return $"Not enough wishes ({settings.Wishes} of {count})";
        }

        var banner = Banners[Math.Clamp(settings.Banner, 0, Banners.Length - 1)];
        var fives = 0;
        var lostAny = false;
        for (var i = 0; i < count; i++)
        {
            if (!settings.FreeWishes) settings.Wishes--;
            settings.Pity++;
            settings.WishTotal++;
            var pity = settings.Pity;
            if (pity >= 90)
            {
                var lost = !settings.Guaranteed && Random.Shared.Next(2) == 0;
                settings.Guaranteed = lost;
                settings.Pity = 0;
                settings.FiveStarTotal++;
                fives++;
                lostAny |= lost;
                settings.LastPull = lost ? "5★ · lost the 50/50" : "5★ · featured!";
            }
            else
            {
                settings.LastPull = Random.Shared.Next(10) == 0 ? "4★ · rate-up" : "3★ weapon";
            }
            history.Add(new Wish(banner, settings.LastPull, pity, DateTime.Now.ToString("HH:mm:ss")));
        }

        if (history.Count > 120) history.RemoveRange(0, history.Count - 120);

        return fives > 0
            ? lostAny ? "A 5★ came home, but it lost the 50/50" : "✦ 5★ featured pull! ✦"
            : count == 10 ? "Ten wishes: no 5★ this time" : "No 5★ this time";
    }

    // One wish at a time until a stop rule or the limit is reached.
    private static string WishUntilStop(AnimeSettings settings, List<Wish> history)
    {
        if (!settings.AutoWish) return "Turn Auto wish on first";
        var made = 0;
        while (made < settings.WishLimit && (settings.FreeWishes || settings.Wishes > 0 || (settings.AutoBuy && settings.Crystals >= 160)))
        {
            var fivesBefore = settings.FiveStarTotal;
            Pull(settings, 1, history);
            made++;
            if (settings.FiveStarTotal > fivesBefore && (settings.StopOnFive || (settings.StopOnLoss && settings.Guaranteed)))
                break;
        }
        return made == 0
            ? "Nothing to wish"
            : $"Wished ×{made} · {settings.LastPull}";
    }

    // ── Code pages ──────────────────────────────────────────────────────

    // A status page: a card per party member, drawn from the settings' list.
    private static void AddPartyStatus(LaniakeaApp<AnimeSettings> menu)
    {
        var hp = new History(90);
        menu.Pages.Add("Party status", ui =>
        {
            hp.Add(70 + 25 * MathF.Sin(Environment.TickCount64 / 900f));
            foreach (var member in menu.Settings.PartyMembers)
            {
                ui.Card(member.Name, card =>
                {
                    card.Text($"Lv. {member.Level} · {member.Role}", TextStyle.Caption, card.Theme.Accent2);
                    var bar = card.Next(10);
                    var filled = bar with { W = bar.W * (0.55f + 0.4f * MathF.Abs(MathF.Sin(member.Level + Environment.TickCount64 / 2000f))) };
                    card.Painter.Fill(bar, card.Theme.Surface3, 5f);
                    card.Painter.Fill(filled, card.Theme.Accent, 5f);
                }, id: "member-" + member.Name);
            }
            ui.Graph("Party HP", hp, min: 0f, max: 100f, suffix: "%");
        }, Icon.User, "Adventure");
    }

    // A table of this session's wishes, with a right-click action.
    private static List<Wish> AddWishHistory(LaniakeaApp<AnimeSettings> menu)
    {
        List<Wish> history =
        [
            new("Starlit Oath", "5★ · featured!", 90, "09:12"),
            new("Moonlit Blossom", "4★ · rate-up", 12, "09:10"),
            new("Moonlit Blossom", "3★ weapon", 11, "09:10"),
        ];
        var columns = new[]
        {
            new TableColumn<Wish>("Banner", w => w.Banner) { Width = 120 },
            new TableColumn<Wish>("Result", w => w.Result),
            new TableColumn<Wish>("Pity", w => w.Pity.ToString()) { Width = 56, SortBy = w => w.Pity, AlignRight = true },
            new TableColumn<Wish>("Time", w => w.When) { Width = 70, AlignRight = true },
        };
        var selected = -1;

        menu.Pages.Add("Wish history", ui =>
        {
            ui.Text("This session's pulls, oldest first. Right-click a row to copy it.", TextStyle.Caption);
            ui.Table("wishes", history, columns, ref selected, visibleRows: 8);
            switch (ui.ContextMenu("wish", ["Copy result"]))
            {
                case 0 when selected >= 0: Clipboard.SetText(history[selected].Result); break;
            }
            if (ui.Button("Clear history"))
            {
                history.Clear();
                selected = -1;
            }
        }, Icon.Layers, "Gacha");
        return history;
    }

    // ── Overlay ─────────────────────────────────────────────────────────

    // Each petal's path comes from its index and the clock, so nothing has to be stored.
    private static void DrawPetals(DrawContext draw, AnimeSettings settings)
    {
        var screen = draw.Target;
        var time = Environment.TickCount64 / 1000f * settings.PetalSpeed;
        for (var i = 0; i < settings.PetalCount; i++)
        {
            var seed = i * 12.9898f;
            var fall = 40f + Fraction(seed * 3.1f) * 50f;                   // pixels a second
            var y = (Fraction(seed) * screen.H + time * fall) % (screen.H + 40f) - 20f;
            var x = Fraction(seed * 7.7f) * screen.W + MathF.Sin(time * 0.8f + i) * 30f;
            var size = 3f + Fraction(seed * 1.3f) * 4f;
            var tilt = MathF.Abs(MathF.Sin(time * 1.5f + i)) * 0.6f + 0.4f;  // a petal turning in the air
            draw.Painter.EllipseFill(screen.Min + new Vector2(x, y), new Vector2(size, size * tilt), settings.PetalColor, 12);
        }
    }

    private static float Fraction(float value) => MathF.Abs(MathF.Sin(value) * 43758.547f) % 1f;
}
