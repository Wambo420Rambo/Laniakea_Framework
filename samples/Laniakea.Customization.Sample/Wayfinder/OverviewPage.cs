using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// The first page, drawn by hand: a picture with text on it is a layout the attributes don't have.
/// It runs every frame and keeps no values of its own.
/// </summary>
public sealed class OverviewPage(LaniakeaApp<WayfinderSettings> menu, WayfinderLayout layout)
{
    private const float ViewHeight = 386f;

    public void Draw(Ui ui)
    {
        // Next reserves a line of the page; what goes into it is up to you.
        DrawValley(ui.Painter, ui.Theme, ui.Next(ViewHeight).Inset(4f));
        ui.Spacer(4f);
        ui.Columns(
            left => WayfinderShapes.Sheet(left, Icon.Sliders, "QUICK SETTINGS", DrawQuickSettings),
            right => WayfinderShapes.Sheet(right, Icon.Crosshair, "CURRENT OBJECTIVE", DrawObjective));
    }

    private void DrawValley(Painter painter, Theme theme, Rect view)
    {
        painter.Fill(view, theme.Surface2, theme.CardRadius);
        SamplePictures.Cover(painter, SamplePictures.WayfinderView, view, theme.CardRadius);

        // Dark towards the left, so the text reads on any picture.
        var (shade, clear) = (Painter.WithAlpha(theme.Base, 0.88f), Painter.WithAlpha(theme.Base, 0f));
        painter.GradientFill(new Rect(view.X + 1f, view.Y + 1f, view.W * 0.62f, view.H - 2f), shade, clear, clear, shade);
        WayfinderShapes.Frame(painter, theme, view, theme.AccentLine, lit: true);

        var text = new Rect(view.X + 28f, view.Y + 24f, view.W * 0.5f, 22f);
        painter.Text(TextStyle.Caption, text, "Demo session · Offline · Sample data", theme.Ink2);
        painter.Text(TextStyle.Body, text with { Y = view.Y + 76f }, "Current region", theme.Accent2);
        painter.TextAt(new Vector2(text.X - 1f, view.Y + 100f), SampleWorld.Region, theme.Ink, 38f, outline: false);

        DrawFact(painter, theme, new Rect(text.X, view.Bottom - 78f, 150f, 50f), "Session time", SampleWorld.SessionTime);
        DrawFact(painter, theme, new Rect(text.X + 170f, view.Bottom - 78f, 180f, 50f), "Active profile", Profile.ActiveName(menu.Settings));

        var place = new Rect(view.Right - 214f, view.Bottom - 50f, 196f, 32f);
        painter.Fill(place, theme.Surface, 8f);
        painter.Diamond(new Vector2(place.X + 18f, place.Center.Y), 6f, theme.Accent);
        painter.Text(TextStyle.Body, place with { X = place.X + 34f }, SampleWorld.ObjectivePlace, theme.Ink);
    }

    private static void DrawFact(Painter painter, Theme theme, Rect area, string label, string value)
    {
        painter.Fill(area with { W = 3f }, theme.Accent, 1.5f);
        painter.Text(TextStyle.Caption, new Rect(area.X + 14f, area.Y, area.W, 20f), label, theme.Ink2);
        painter.TextAt(new Vector2(area.X + 14f, area.Y + 24f), value, theme.Ink, 20f, outline: false);
    }

    // The same values as on the settings pages. menu.Set writes them, so a change here is saved
    // and reported like one made on the settings page.
    private void DrawQuickSettings(Ui ui)
    {
        var settings = menu.Settings;
        if (layout.Switch(ui, "Enhanced interaction hints", settings.Gameplay.InteractionHints))
            menu.Set(s => { s.Gameplay.InteractionHints = !s.Gameplay.InteractionHints; });
        if (layout.Switch(ui, "Auto-pickup common materials", settings.Gameplay.PicksUpCommonMaterials))
            menu.Set(s => { s.Gameplay.PicksUpCommonMaterials = !s.Gameplay.PicksUpCommonMaterials; });
        if (layout.Switch(ui, "Show world compass", settings.World.ShowCompass))
            menu.Set(s => { s.World.ShowCompass = !s.World.ShowCompass; });
    }

    private static void DrawObjective(Ui ui)
    {
        var (theme, painter) = (ui.Theme, ui.Painter);
        var area = ui.Next(theme.RowHeight * 3f + theme.RowGap * 2f);
        painter.TextAt(area.Min + new Vector2(0f, 4f), SampleWorld.Objective, theme.Ink, 19f, outline: false);

        // The distance is what a player looks for, so it is the big number.
        painter.Text(TextStyle.Caption, new Rect(area.X, area.Y + 44f, 120f, 20f), "Distance", theme.Ink2);
        painter.TextAt(area.Min + new Vector2(0f, 66f), SampleWorld.Distance, theme.Accent, 34f, outline: false);
        painter.Text(TextStyle.Caption, new Rect(area.X + 150f, area.Y + 44f, 120f, 20f), "Direction", theme.Ink2);
        painter.TextAt(area.Min + new Vector2(150f, 74f), SampleWorld.Direction, theme.Ink, 22f, outline: false);
        WayfinderShapes.Rose(painter, theme, new Vector2(area.Right - 52f, area.Y + 60f), 46f, heading: MathF.PI / 4f);
    }
}
