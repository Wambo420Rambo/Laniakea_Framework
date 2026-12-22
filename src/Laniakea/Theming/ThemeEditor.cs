using System.Numerics;
using Laniakea.Builtin;
using Laniakea.Rendering;

namespace Laniakea.Theming;

/// <summary>
/// The Theme page's "Edit colours": a panel with every colour of the picked
/// theme. Changes show at once; Save writes a theme file (only what differs
/// from the picked theme) into the themes folder and picks it.
/// </summary>
internal static class ThemeEditor
{
    public const string PanelName = "Theme editor";

    private static readonly string[] Labels = ThemeTokens.Colours.Select(p => Model.Labels.FromName(p.Name)).ToArray();

    public static void Open(PanelList panels, MenuPages pages)
    {
        if (panels[PanelName] is { } open)
        {
            open.Visible = true;
            open.BringToFront();
            return;
        }

        var panel = panels.Add(PanelName, ui => Draw(ui, pages), new Vector2(60f, 60f), new Vector2(560f, 640f));
        panel.Closable = true;
        panel.Closed = () => panels.Remove(PanelName);
        panel.Visible = true;
        panel.BringToFront();
    }

    internal static void SaveNew(string path, string json)
    {
        var text = Persistence.FileLimits.CheckedText(json, Persistence.FileLimits.ThemeBytes, "theme");
        Persistence.BackgroundWriter.WriteFile(path, text, overwrite: false);
    }

    internal static bool ReloadSaved(ThemeRegistry themes, string name)
    {
        themes.Reload();
        return themes.Get(name) is not null;
    }

    private static void Draw(Ui ui, MenuPages pages)
    {
        var theme = Start(pages);
        ui.Text("Changes show at once. Save keeps them as a theme file you can pick and share.", TextStyle.Caption, ui.Theme.Ink3);
        ui.Spacer(4f);
        var half = (Labels.Length + 1) / 2;
        ui.Columns(left => Colours(left, pages, theme, 0, half), right => Colours(right, pages, theme, half, Labels.Length));
        ui.Spacer(6f);

        if (ui.Button("Save as theme") && pages.Themes.Folder is { } folder)
        {
            var name = FreeName(pages, "My theme");
            try
            {
                Directory.CreateDirectory(folder);
                SaveNew(Path.Combine(folder, name + ".json"), ThemeJson.Write(theme, pages.Picked, name, pages.Preset));
                if (!ReloadSaved(pages.Themes, name))
                {
                    Host.Notifications.Show($"Saved {name} to disk. The theme is not available yet. Your edits are still open.", NoticeKind.Info);
                    return;
                }
                pages.Preset = name;
                pages.EditedTheme = null;
                ui.MarkChanged();
                Host.Notifications.Show($"Saved the theme \"{name}\"", NoticeKind.Success);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Host.Notifications.Show($"Couldn't save the theme: {error.Message}", NoticeKind.Error);
            }
        }

        ui.Same();
        if (ui.Button("Copy JSON"))
        {
            if (Builtin.MenuPages.CopyCode(() => ThemeJson.Write(theme, pages.Picked, pages.Preset + " (edited)", pages.Preset), Clipboard.TrySetText))
                Host.Notifications.Show("Copied the theme as JSON", NoticeKind.Success);
        }

        ui.Same();
        if (ui.Button("Undo changes") && pages.EditedTheme is not null)
        {
            Undo(pages);
            ui.MarkChanged(); // the accent is a saved setting
        }

        ui.Same();
        if (ui.Button("Close")) pages.CloseEditor?.Invoke();
    }

    private static void Colours(Ui ui, MenuPages pages, Theme theme, int from, int to)
    {
        for (var i = from; i < to; i++)
        {
            var property = ThemeTokens.Colours[i];
            var colour = (Vector4)property.GetValue(theme)!;
            if (ui.Color(Labels[i], ref colour)) theme = Edit(pages, theme, property, colour);
        }
    }

    /// <summary>The theme the editor shows: the edits so far, else the picked theme with the page's accent (what the menu draws).</summary>
    internal static Theme Start(MenuPages pages)
    {
        if (pages.EditedTheme is { } edited) return edited;
        var picked = pages.Picked;
        var accent = pages.Accent with { W = 1f };
        return accent == picked.Accent with { W = 1f } ? picked : ThemeLook.WithAccent(picked, accent);
    }

    /// <summary>
    /// One colour changed in the editor. The accent brings its tints and becomes the Theme
    /// page's accent too, which the menu puts on top of the edited theme.
    /// </summary>
    internal static Theme Edit(MenuPages pages, Theme theme, System.Reflection.PropertyInfo property, Vector4 colour)
    {
        if (pages.EditedTheme is null) pages.AccentBeforeEdit = pages.Accent; // the first change since the last save or undo
        if (property.Name == nameof(Theme.Accent))
        {
            theme = ThemeLook.WithAccent(theme, colour with { W = 1f });
            pages.Accent = theme.Accent;
        }
        else
        {
            theme = ThemeTokens.With(theme, property, colour);
        }

        pages.EditedTheme = theme;
        return theme;
    }

    /// <summary>Throws the edits away: the colours and the accent the first change replaced.</summary>
    internal static void Undo(MenuPages pages)
    {
        if (pages.EditedTheme is null) return;
        pages.Accent = pages.AccentBeforeEdit;
        pages.EditedTheme = null;
    }

    private static string FreeName(MenuPages pages, string start)
    {
        var name = start;
        for (var n = 2; pages.Themes.Get(name) is not null || File.Exists(Path.Combine(pages.Themes.Folder!, name + ".json")); n++)
            name = $"{start} {n}";
        return name;
    }
}
