using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Rendering;
using Laniakea.Theming;

namespace Laniakea.Builtin;

/// <summary>Everything the overlay draws from: the whole menu (the developer's pages, then Laniakea UI's), its live look, and Laniakea UI's own pages.</summary>
internal sealed record MenuSetup(MenuModel Model, MenuPages? Pages, Skin Skin, ChangeTracker Changes)
{
    /// <summary>Makes a new settings object with the class's defaults (for Reset and snapshots), or null if the class has no parameterless constructor.</summary>
    public Func<object>? CreateDefaults { get; init; }

    /// <summary>This app's state (pictures, fonts, notices, sounds, icons), from creation on.</summary>
    public Host.LaniakeaContext Context { get; init; } = Host.LaniakeaContext.Claim();

    /// <summary>Config codes for the developer's settings.</summary>
    public required ConfigSharing Sharing { get; init; }

    /// <summary>Builds the menu. Mistakes in the settings class throw <see cref="InvalidOperationException"/>.</summary>
    public static MenuSetup Build(object settings, LaniakeaOptions options)
    {
        var user = MenuModel.Build(settings);
        foreach (var row in user.AllRows)
        {
            if (row.Control is Lists.IReservesKeys keys) keys.Reserve(options.MenuKey, options.PanicKey); // a bind, or a list of them
            if (row.Hotkey is not { Key: var key } hotkey) continue;
            hotkey.Reserve(options.MenuKey, options.PanicKey);
            if (hotkey.Accepts(key)) continue;
            var reserved = key == options.MenuKey ? "menu" : key == options.PanicKey ? "panic" : null;
            if (reserved is null) continue;
            throw new InvalidOperationException(
                $"{settings.GetType().Name}.{row.Member!.Name}: its default Hotkey = {key} is also the {reserved} key. " +
                $"Change the Hotkey, or LaniakeaOptions.{char.ToUpperInvariant(reserved[0])}{reserved[1..]}Key.");
        }

        var persisted = user.AllRows.Where(row => row.Member is { Persisted: true }).ToArray();
        var emittedKeys = persisted.Where(row => row.Saved)
            .Select(row => (Key: row.Member!.SavedName, Row: row))
            .Concat(user.AllRows.Where(row => row.Member is not null && row.Hotkey is not null) // [NotSaved] rows' hotkeys are saved too
                .Select(row => (Key: Hotkey.JsonName(row.Member!.SavedName), Row: row)));
        var clash = emittedKeys.GroupBy(entry => (entry.Row.Store, entry.Key))
            .FirstOrDefault(group => group.Count() > 1);
        if (clash is not null)
            throw new InvalidOperationException(
                $"{string.Join(" and ", clash.Select(entry => entry.Row.Member!.Name))} are all saved as \"{clash.Key.Key}\". Give each its own [SavedAs] name.");
        // Trimmed or Native AOT: every saved value must be writable without reflection; say which isn't, now.
        if (!Fallback.Allowed && user.AllRows.Where(row => row.Saved).Select(row => SavedProblem(settings, row)).OfType<string>().FirstOrDefault() is { } problem)
            throw new InvalidOperationException(problem);
        var skin = new Skin(options.Theme);
        var type = settings.GetType();
        Func<object>? createDefaults = Shapes.CanCreate(type) ? () => Shapes.Create(type) : null;
        var changes = new ChangeTracker(user.AllRows, createDefaults);
        var sharing = new ConfigSharing(() => user.AllRows, options.AppId, changes)
        {
            Version = options.SettingsVersion, Migrate = options.OnMigrate,
        };
        if (!options.ConfigsPage && !options.ShowsThemePage)
        {
            var plain = new MenuSetup(user, null, skin, changes) { CreateDefaults = createDefaults, Sharing = sharing };
            ApplyFiles(plain, options);
            return plain;
        }

        var themes = new ThemeRegistry(options.Theme, options.ExtraThemes, options.ThemesPath(),
            problem => Host.Notifications.Show(problem, NoticeKind.Error));
        var configs = new ConfigStore(() => user.AllRows, options.ConfigsPath(), changes)
        {
            Version = options.SettingsVersion,
            Migrate = options.OnMigrate,
        };
        var pages = new MenuPages(configs, options.Theme, sharing, themes, options);
        var own = MenuModel.Build(pages, Rows.MenuStore)
            .Only(page => page.Name == MenuPages.ConfigsPage ? options.ConfigsPage : options.ShowsThemePage)
            .Map(page => page.Name == MenuPages.ThemePage ? MenuPages.ThemeCards(page, options.ThemePageParts) : page);
        var themeRows = own.Pages.Where(page => page.Name == MenuPages.ThemePage)
            .SelectMany(page => page.Sections).SelectMany(section => section.AllRows).ToList();
        pages.ThemeRows = () => themeRows;
        var setup = new MenuSetup(MenuModel.Combine(user, own), pages, skin, changes) { CreateDefaults = createDefaults, Sharing = sharing };
        ApplyFiles(setup, options);
        return setup;
    }

    private static void ApplyFiles(MenuSetup setup, LaniakeaOptions options)
    {
        setup.Context.KeyboardNavigationRequested = options.KeyboardNavigation;
        setup.Context.CaptureKeyboardNavigation();
        setup.Context.ReserveKeys(options.MenuKey, options.PanicKey);
        setup.Context.PicturePrefix = options.EffectiveIdentity.PicturePrefix;
        setup.Context.PictureFolder = options.PictureFolderRoot;
        setup.Context.StorePickedPictures = options.StorePickedPictures;
        setup.Context.FallbackFolder = options.StorageFallbackFolder;
        // On both paths: an app without the Configs and Theme pages translates too.
        setup.Context.Translate = options.Translate;
        // The start corner; LaniakeaApp.NotificationCorner changes it later (without the Theme page).
        setup.Context.Notices.Corner = options.NotificationCorner;
    }

    /// <summary>Why a saved row's value can't be written (no generated JSON metadata for its type), or null.</summary>
    internal static string? SavedProblem(object settings, Row row)
    {
        try
        {
            _ = row.Control.Save(row.Member);
            return null;
        }
        catch (NotSupportedException error)
        {
            return $"{settings.GetType().Name}.{row.Member!.Name} can't be saved. {error.Message}";
        }
    }
}
