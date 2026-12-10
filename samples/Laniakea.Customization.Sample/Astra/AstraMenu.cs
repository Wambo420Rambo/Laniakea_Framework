namespace Laniakea.Customization.Astra;

/// <summary>Puts Astra together: the settings, the window and the theme that follows the Appearance page.</summary>
public static class AstraMenu
{
    private const string SettingsFile = "astra.json";

    public static void Run()
    {
        using var menu = Create(SampleMode.DataDirectory(Mode.Custom));
        menu.Run();
    }

    public static LaniakeaApp<AstraSettings> Create(string folder)
    {
        var settings = new AstraSettings(new SaveStatus(Path.Combine(folder, SettingsFile)));
        var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "ASTRA",
            DataDirectory = folder,
            SettingsFile = SettingsFile,
            AutoSave = true,
            PanicKey = Key.End,
            Theme = AstraTheme.For(settings.Appearance),

            Fonts = SampleFonts.Files,

            // The one line that replaces the standard window. The pages, saving and undo stay Laniakea UI's.
            DrawLayout = new AstraLayout(settings.Appearance).Draw,
        });

        // The theme is worked out from the settings, so every way to change them (a click,
        // undo, Reset appearance, the settings file at start-up) goes through this one line.
        menu.Changed += _ => menu.Theme = AstraTheme.For(settings.Appearance);
        return menu;
    }
}
