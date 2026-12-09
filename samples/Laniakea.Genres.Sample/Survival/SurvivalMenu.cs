using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Genres.Survival;

/// <summary>Starts the survival menu: attribute pages plus a minimap panel that draws the user's markers.</summary>
public static class SurvivalMenu
{
    public static int Run()
    {
        var settings = new SurvivalSettings();
        using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "Overgrowth",
            DataDirectory = "data/survival", // each example keeps its own settings and configs
            // Spelled out, so the sample doesn't depend on Laniakea UI's defaults.
            MenuKey = Key.Insert,   // show / hide
            PanicKey = Key.End,     // close the whole app at once
            AutoSave = true,        // keep changes without a Save button
            ConfigsPage = true,     // save / load / share configs
            ThemePage = true,       // accent, opacity, the theme list
            ThemesFolder = "themes",
            Theme = GenreThemes.Overgrowth,
            ExtraThemes = GenreThemes.All,
        });

        // A panel the user drags and resizes; it stays up as a HUD with the menu closed.
        var minimap = menu.Panels.Add("Minimap", ui =>
        {
            var area = ui.Next(ui.Width);
            var painter = ui.Painter;
            var theme = ui.Theme;
            painter.Fill(area, theme.Surface2, 6f);
            // A pretend river and a grid, so the map is not empty.
            painter.Line(area.Min + new Vector2(0, area.H * 0.7f), area.Min + new Vector2(area.W, area.H * 0.4f), theme.Accent2Line, 6f);
            for (var i = 1; i < 4; i++)
            {
                var step = i / 4f;
                painter.Line(area.Min + new Vector2(area.W * step, 0), area.Min + new Vector2(area.W * step, area.H), theme.Line);
                painter.Line(area.Min + new Vector2(0, area.H * step), area.Min + new Vector2(area.W, area.H * step), theme.Line);
            }
            if (settings.MapMarkers)
                foreach (var marker in settings.Markers)
                {
                    var at = area.Min + new Vector2(marker.X, marker.Y) / 100f * area.Size;
                    painter.Diamond(at, 5f * settings.MapZoom, marker.Colour);
                    painter.TextAt(at + new Vector2(8, -8), marker.Name, theme.Ink, theme.CaptionFontSize);
                }
            painter.CircleFill(area.Center, 4f, theme.Mint); // "you"
            painter.Border(area, theme.Line2, 6f);
        }, position: new Vector2(40, 300), size: new Vector2(230, 260));
        minimap.ShowsWhenClosed = true;
        minimap.Closable = true;
        minimap.Closed = () => menu.Set(s => s.Minimap = false);
        menu.Watch(s => s.Minimap, on => minimap.Visible = on);
        minimap.Visible = settings.Minimap;

        // React to a setting, whatever changed it (the user, a config, a hotkey).
        menu.Watch(s => s.InstantGather, on =>
        {
            if (on) LaniakeaMenu.Notify("Instant gather is very obvious to other players", NoticeKind.Error);
        });

        menu.Run();
        return 0;
    }
}
