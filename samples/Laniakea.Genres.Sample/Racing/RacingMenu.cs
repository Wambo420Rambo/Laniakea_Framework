using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Genres.Racing;

/// <summary>
/// Starts the racing menu: attribute pages, a speedometer HUD panel, and a telemetry
/// code page fed by a pretend car (a sine wave stands in for the game's speed).
/// </summary>
public static class RacingMenu
{
    private sealed record Lap(int Number, float Seconds)
    {
        public string NumberText { get; } = Number.ToString();
        public string TimeText { get; } = TimeSpan.FromSeconds(Seconds).ToString(@"m\:ss\.fff");
    }

    public static int Run()
    {
        var settings = new RacingSettings();
        using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "Neon Drift",
            DataDirectory = "data/racing", // each example keeps its own settings and configs
            // Spelled out, so the sample doesn't depend on Laniakea UI's defaults.
            MenuKey = Key.Insert,   // show / hide
            PanicKey = Key.End,     // close the whole app at once
            AutoSave = true,        // keep changes without a Save button
            ConfigsPage = true,     // save / load / share configs
            ThemePage = true,       // accent, opacity, the theme list
            ThemesFolder = "themes",
            Theme = GenreThemes.NeonDrift,
            ExtraThemes = GenreThemes.All,
        });

        var speed = new History(150);
        var rpm = new History(150);
        List<Lap> laps = [new(1, 83.412f), new(2, 81.905f), new(3, 82.377f), new(4, 80.998f)];
        var columns = new[]
        {
            new TableColumn<Lap>("Lap", l => l.NumberText) { Width = 60 },
            new TableColumn<Lap>("Time", l => l.TimeText) { SortBy = l => l.Seconds, AlignRight = true },
        };
        var selectedLap = -1;

        // The pretend car: one sample a frame, read by the page and the panel.
        float Speed() => 120f + 80f * MathF.Sin(Environment.TickCount64 / 1400f) * settings.Power / 100f;
        void Sample()
        {
            var now = Speed();
            if (speed.Count == 0 || MathF.Abs(speed.Latest - now) > 0.01f)
            {
                speed.Add(now);
                rpm.Add(Math.Clamp(now * 45f, 900f, settings.RevLimit));
            }
        }

        menu.Pages.Add("Telemetry", ui =>
        {
            Sample();
            ui.Columns(
                left => left.Graph("Speed", speed, min: 0f, suffix: settings.Unit == Unit.Kmh ? " km/h" : " mph"),
                right => right.Graph("RPM", rpm, min: 0f, max: settings.RevLimit));
            ui.Card("Lap times", card =>
            {
                card.Table("laps", laps, columns, ref selectedLap, visibleRows: 5);
                if (card.Button("Add a lap")) laps.Add(new(laps.Count + 1, 80f + Random.Shared.NextSingle() * 4f));
            });
        }, Icon.Radar, "Driving");

        // The HUD: a speedometer arc that stays on screen with the menu closed.
        var hud = menu.Panels.Add("Speed", ui =>
        {
            Sample();
            var area = ui.Next(110);
            var painter = ui.Painter;
            var theme = ui.Theme;
            var centre = new Vector2(area.Center.X, area.Max.Y - 10);
            var share = Math.Clamp(speed.Latest / 260f, 0f, 1f);
            painter.Arc(centre, 80, MathF.PI, MathF.PI * 2, theme.Surface3, 8f);
            painter.Arc(centre, 80, MathF.PI, MathF.PI * (1 + share), theme.Accent, 8f);
            var shown = settings.Unit == Unit.Kmh ? speed.Latest : speed.Latest * 0.621f;
            painter.TextAt(centre - new Vector2(0, 40), shown.ToString("0"), theme.Ink, 30f, Align.Center);
            painter.TextAt(centre - new Vector2(0, 12), settings.Unit == Unit.Kmh ? "km/h" : "mph", theme.Accent2, theme.CaptionFontSize, Align.Center);
            if (settings.RpmBar)
            {
                var bar = ui.Next(6);
                painter.Fill(bar, theme.Surface3, 3f);
                painter.Fill(bar with { W = bar.W * Math.Clamp(rpm.Latest / settings.RevLimit, 0f, 1f) }, theme.Accent2, 3f);
            }
        }, position: new Vector2(40, 480), size: new Vector2(230, 170));
        hud.ShowsWhenClosed = true;
        hud.Closable = true;
        hud.Closed = () => menu.Set(s => s.SpeedPanel = false);
        menu.Watch(s => s.SpeedPanel, on => hud.Visible = on);
        hud.Visible = settings.SpeedPanel;

        menu.Run();
        return 0;
    }
}
