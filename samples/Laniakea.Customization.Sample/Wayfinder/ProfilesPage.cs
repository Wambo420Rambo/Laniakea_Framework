using System.Numerics;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder;

/// <summary>The Profiles page: the three profiles side by side, each with a picture of its HUD, and two switches.</summary>
public sealed class ProfilesPage(LaniakeaApp<WayfinderSettings> menu, WayfinderLayout layout)
{
    private const float CardHeight = 498f;
    private const float PictureHeight = 310f;

    public void Draw(Ui ui)
    {
        var active = Profile.ActiveName(menu.Settings);
        var line = ui.Next(CardHeight);
        var gap = ui.Theme.ColumnGap;
        var width = (line.W - gap * (Profile.All.Length - 1)) / Profile.All.Length;
        for (var i = 0; i < Profile.All.Length; i++)
            DrawProfile(ui, new Rect(line.X + i * (width + gap), line.Y, width, line.H), Profile.All[i], Profile.All[i].Name == active);

        ui.Spacer(4f);
        WayfinderShapes.Sheet(ui, Icon.Eye, "MENU ACCESSIBILITY", DrawAccessibility);
    }

    private void DrawProfile(Ui ui, Rect card, Profile profile, bool active)
    {
        var (theme, painter) = (ui.Theme, ui.Painter);
        Neon.Panel(painter, theme, card, theme.CardRadius);
        HudView.DrawScene(painter, theme, new Rect(card.X + 12f, card.Y + 12f, card.W - 24f, PictureHeight), profile.Preview, active ? theme.Accent2 : theme.Line2, active);

        var text = new Rect(card.X + 18f, card.Y + PictureHeight + 14f, card.W - 36f, 36f);
        painter.TextAt(text.Min + new Vector2(0f, 8f), profile.Name, active ? theme.Accent2 : theme.Ink, 21f, outline: false);
        text = text with { Y = text.Bottom + 4f, H = 21f };
        foreach (var value in profile.Values)
        {
            painter.Text(TextStyle.Body, text, value, theme.Ink2);
            text = text with { Y = text.Bottom };
        }

        var button = new Rect(card.X + 18f, card.Bottom - 50f, card.W - 36f, 36f);
        if (active)
        {
            painter.Line(button.Min, button.Min with { X = button.Right }, theme.Line2);
            painter.Diamond(new(button.X + 8f, button.Center.Y + 2f), 7f, theme.Accent);
            painter.Text(TextStyle.Caption, button with { X = button.X + 26f, Y = button.Y + 2f }, "Active", theme.Accent2);
        }
        // Three buttons with the same text: the id tells them apart.
        else if (layout.Button(ui, button, "Apply profile", id: profile.Name))
        {
            menu.Set(profile.Apply);
            LaniakeaMenu.Notify($"{profile.Name} applied", NoticeKind.Success);
        }
    }

    // A profile leaves values it doesn't list alone, so these need a way back off.
    private void DrawAccessibility(Ui ui) => ui.Columns(
        left =>
        {
            if (layout.Switch(left, "High contrast", menu.Settings.HighContrast)) menu.Set(s => { s.HighContrast = !s.HighContrast; });
        },
        right =>
        {
            if (layout.Switch(right, "Reduce motion", menu.Settings.ReduceMotion)) menu.Set(s => { s.ReduceMotion = !s.ReduceMotion; });
        });
}
