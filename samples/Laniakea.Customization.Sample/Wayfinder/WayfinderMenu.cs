namespace Laniakea.Customization.Wayfinder;

/// <summary>
/// Puts Wayfinder together. The settings pages come from attributes; the pages that show
/// something other than settings are drawn by a class each and added here.
/// </summary>
public static class WayfinderMenu
{
    public static void Run()
    {
        using var menu = Create(SampleMode.DataDirectory(Mode.Complex));
        menu.Run();
    }

    public static LaniakeaApp<WayfinderSettings> Create(string folder)
    {
        var settings = new WayfinderSettings();
        var layout = new WayfinderLayout(settings);
        var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "WAYFINDER",
            DataDirectory = folder,
            SettingsFile = "wayfinder.json",
            AutoSave = true,
            PanicKey = Key.End,
            Theme = WayfinderTheme.For(settings),
            Fonts = SampleFonts.Files,
            DrawLayout = layout.Draw,
        });

        // Gameplay, World & HUD and Controls are already there, from WayfinderSettings.
        // Insert(0) goes before them, Add after them.
        menu.Pages.Insert(0, "Overview", new OverviewPage(menu, layout).Draw, Icon.Globe);
        menu.Pages.Add("Activity Log", new ActivityLogPage(new ActivityLog(), layout).Draw, Icon.Layers);
        menu.Pages.Add("Profiles", new ProfilesPage(menu, layout).Draw, Icon.User);
        menu.Pages.Add("About", AboutPage.Draw, Icon.Picture);

        layout.Kept = new KeptSettings(menu);
        var panels = new HudPanels(menu.Panels, settings.World);

        // Raised for every change, and for the values read from the settings file at start-up.
        menu.Changed += _ =>
        {
            menu.Theme = WayfinderTheme.For(settings);
            panels.Follow(settings.World);
        };
        return menu;
    }
}
