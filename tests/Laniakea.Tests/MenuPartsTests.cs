using System.Numerics;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

/// <summary>
/// What a plain <c>new LaniakeaOptions()</c> gives (every extra off), and the menu
/// parts, Theme page cards and start values the developer can set.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class MenuPartsTests : IDisposable
{
    public sealed class Sample
    {
        [Slider(0, 1000)] public float Fov = 90;
        [Toggle(Hotkey = Key.F6)] public bool Esp;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-parts-{Guid.NewGuid():N}");

    public MenuPartsTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string NewTitle() => "parts-" + Guid.NewGuid().ToString("N");

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    // ── Plain defaults ─────────────────────────────────────────────────

    [Fact]
    public void The_plain_defaults_are_documented_ones()
    {
        var options = new LaniakeaOptions();
        Assert.False(options.AutoSave);
        Assert.False(options.ConfigsPage);
        Assert.False(options.ThemePage);
        Assert.Null(options.ThemesFolder);
        Assert.False(options.LogPage);
        Assert.Equal(Key.Insert, options.MenuKey);
        Assert.Equal(Key.None, options.PanicKey);
        Assert.Equal(MenuParts.All, options.MenuParts);
        Assert.Equal(ThemePageParts.All, options.ThemePageParts);
        Assert.True(options.Notifications);
        Assert.Equal(ScreenCorner.BottomRight, options.NotificationCorner);
        Assert.Equal(3.5f, options.NotificationSeconds);
        Assert.False(options.Watermark);
        Assert.Equal(100, options.UiScale);
        Assert.True(options.SingleInstance);
        Assert.False(options.ShowInTaskbar);
        Assert.False(options.ExcludeFromCapture);
        Assert.True(options.BindsWhileMenuOpen);
        Assert.Null(options.Translate);
    }

    [Fact]
    public void With_the_plain_defaults_the_menu_has_only_your_pages_and_saves_nothing()
    {
        var file = Path.Combine(_folder, "s.json");
        var settings = new Sample();
        using (var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = NewTitle(), SettingsFile = file, ErrorDialog = ErrorDialog.Never }))
        {
            Assert.Null(app.Setup.Pages);
            Assert.DoesNotContain(app.Setup.Model.Pages, page => page.Name is MenuPages.ConfigsPage or MenuPages.ThemePage);
            var frame = app.Attach(new FakeBackend());
            Fonts.UseBuiltIn();
            Frame(frame);
            settings.Fov = 120;
            Frame(frame);
        }

        Assert.False(File.Exists(file));
    }

    [Fact]
    public void With_the_plain_defaults_translate_notifications_and_the_scale_still_apply()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions { Title = NewTitle(), ErrorDialog = ErrorDialog.Never });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var notices = app.Runtime!.Context.Notices;
        Assert.True(notices.Enabled);
        Assert.Equal(ScreenCorner.BottomRight, notices.Corner);
        Assert.Equal(3.5f, notices.Seconds);
        Assert.Equal(1f, app.Setup.Skin.Scale);
    }

    // ── Start values without the Theme page ────────────────────────────

    [Fact]
    public void Notification_and_scale_options_apply_without_the_Theme_page()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never,
            Notifications = false, NotificationCorner = ScreenCorner.TopLeft, NotificationSeconds = 6f, UiScale = 120,
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var notices = app.Runtime!.Context.Notices;
        Assert.False(notices.Enabled);
        Assert.Equal(ScreenCorner.TopLeft, notices.Corner);
        Assert.Equal(6f, notices.Seconds);
        Assert.Equal(1.2f, app.Setup.Skin.Scale, 3);
    }

    [Fact]
    public void The_notification_corner_changes_while_the_menu_runs()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never, NotificationCorner = ScreenCorner.TopLeft,
        });
        app.NotificationCorner = ScreenCorner.BottomLeft; // before Run: kept when the menu starts
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var notices = app.Runtime!.Context.Notices;
        Assert.Equal(ScreenCorner.BottomLeft, notices.Corner);

        app.NotificationCorner = ScreenCorner.TopRight; // while running: from the next frame
        Frame(frame);
        Assert.Equal(ScreenCorner.TopRight, notices.Corner);
        Assert.Equal(ScreenCorner.TopRight, app.NotificationCorner);
        Assert.Throws<ArgumentOutOfRangeException>(() => app.NotificationCorner = (ScreenCorner)9);
    }

    [Fact]
    public void With_the_Theme_page_the_notification_corner_from_code_is_the_pages_choice()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never, ThemePage = true,
        });
        app.NotificationCorner = ScreenCorner.TopLeft;
        Assert.Equal(ScreenCorner.TopLeft, app.Setup.Pages!.NotificationCorner);
        app.Setup.Pages.Apply(app.Setup.Skin); // the page applies its choice to the current context's notices
        Assert.Equal(ScreenCorner.TopLeft, Notifications.Corner);
    }

    [Fact]
    public void The_translation_changes_while_the_menu_runs_and_forgets_the_old_one()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never, Translate = text => text == "Save" ? "Speichern" : null,
        });
        var context = app.Setup.Context;
        Assert.Equal("Speichern", context.Tr("Save"));

        app.Translate = text => text == "Save" ? "Guardar" : null;
        Assert.Equal("Guardar", context.Tr("Save"));
        app.Translate = null;
        Assert.Equal("Save", context.Tr("Save"));
        Assert.Null(app.Translate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Worker_look_updates_wait_for_the_next_attached_frame(bool themePage)
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never, ThemePage = themePage,
            NotificationCorner = ScreenCorner.TopLeft,
            Translate = text => text == "Save" ? "Speichern" : null,
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var context = app.Runtime!.Context;
        Assert.Equal("Speichern", context.Tr("Save"));
        Assert.Equal(ScreenCorner.TopLeft, context.Notices.Corner);

        RunWorker(() =>
        {
            app.Translate = text => text == "Save" ? "Guardar" : null;
            app.NotificationCorner = ScreenCorner.TopRight;
        });
        Assert.Equal("Speichern", context.Tr("Save"));
        Assert.Equal(ScreenCorner.TopLeft, app.NotificationCorner);
        Assert.Equal(ScreenCorner.TopLeft, context.Notices.Corner);

        Frame(frame);
        Assert.Equal("Guardar", context.Tr("Save"));
        Assert.Equal(ScreenCorner.TopRight, app.NotificationCorner);
        Assert.Equal(ScreenCorner.TopRight, context.Notices.Corner);
        if (themePage) Assert.Equal(ScreenCorner.TopRight, app.Setup.Pages!.NotificationCorner);

        RunWorker(() => app.Translate = null);
        Assert.Equal("Guardar", context.Tr("Save"));
        Frame(frame);
        Assert.Null(app.Translate);
        Assert.Equal("Save", context.Tr("Save"));
    }

    private static void RunWorker(Action action)
    {
        // Keep the test and the ImGui context on the same host thread across frames.
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "The menu setter blocked the worker before the next frame.");
        Assert.Null(error);
    }

    [Fact]
    public void The_options_are_the_Theme_pages_start_values_and_its_reset_goes_back_to_them()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = NewTitle(), ErrorDialog = ErrorDialog.Never, ThemePage = true,
            NotificationCorner = ScreenCorner.TopRight, NotificationSeconds = 5f, UiScale = 110, Watermark = true,
        });
        var pages = app.Setup.Pages!;
        Assert.Equal(ScreenCorner.TopRight, pages.NotificationCorner);
        Assert.Equal(5f, pages.NotificationSeconds);
        Assert.Equal(110, pages.Scale);
        Assert.True(pages.Watermark);

        pages.NotificationCorner = ScreenCorner.BottomLeft;
        pages.Scale = 90;
        pages.ResetTheme();
        Assert.Equal(ScreenCorner.TopRight, pages.NotificationCorner);
        Assert.Equal(110, pages.Scale);
    }

    // ── Theme page cards ───────────────────────────────────────────────

    [Fact]
    public void The_Theme_page_shows_only_the_chosen_cards()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions
        {
            ThemePage = true, ThemePageParts = ThemePageParts.Colours | ThemePageParts.Size,
        });
        var theme = Assert.Single(setup.Model.Pages, page => page.Name == MenuPages.ThemePage);
        Assert.Equal(["Colours", "Size"], theme.Sections.Select(section => section.Title));
        Assert.DoesNotContain(setup.Model.AllRows, row => row.Member?.Name == nameof(MenuPages.Watermark));
    }

    [Fact]
    public void Every_Theme_page_card_has_a_flag()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions { ThemePage = true, ThemePageParts = ThemePageParts.Overlay });
        var theme = Assert.Single(setup.Model.Pages, page => page.Name == MenuPages.ThemePage);
        Assert.Equal(["Overlay"], theme.Sections.Select(section => section.Title));

        var all = MenuSetup.Build(new Sample(), new LaniakeaOptions { ThemePage = true });
        Assert.Equal(["Colours", "Background", "Size", "Overlay"],
            all.Model.Pages.Single(page => page.Name == MenuPages.ThemePage).Sections.Select(section => section.Title));
    }

    [Fact]
    public void No_Theme_page_cards_means_no_Theme_page()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions { ThemePage = true, ThemePageParts = ThemePageParts.None });
        Assert.Null(setup.Pages);
        Assert.DoesNotContain(setup.Model.Pages, page => page.Name == MenuPages.ThemePage);
    }

    // ── Menu parts ─────────────────────────────────────────────────────

    [Fact]
    public void Without_the_close_button_the_X_has_no_width()
    {
        var window = new Rect(0, 0, 900, 600);
        var skin = new Skin(Themes.Dark);
        Assert.True(new TopBar(skin).CloseButton(window).W > 0f);
        Assert.Equal(0f, new TopBar(skin, closeButton: false).CloseButton(window).W);
    }

    [Fact]
    public void Right_click_reset_and_its_notice_follow_the_menu_parts()
    {
        Assert.Equal((120f, false), Reset(MenuParts.All & ~MenuParts.ResetOnRightClick));
        Assert.Equal((90f, false), Reset(MenuParts.All & ~MenuParts.Notices));
        Assert.Equal((90f, true), Reset(MenuParts.All));
    }

    // Changes Fov, right-clicks its label and returns the value and whether a reset notice showed.
    private (float Fov, bool Notice) Reset(MenuParts parts)
    {
        var settings = new Sample();
        using var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = NewTitle(), ErrorDialog = ErrorDialog.Never, MenuParts = parts });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Notifications.Clear();
        settings.Fov = 120;
        Frame(frame);
        app.Runtime!.Interaction.ResetRequested = app.Setup.Model.RowsOf(nameof(Sample.Fov))[0];
        Frame(frame);
        return (settings.Fov, Notifications.Current.Any(text => text.Contains("back to its default")));
    }

    [Fact]
    public void Ctrl_Z_does_nothing_without_the_Undo_part()
    {
        Assert.Equal(120f, Undo(MenuParts.All & ~MenuParts.Undo));
        Assert.Equal(90f, Undo(MenuParts.All));
    }

    private float Undo(MenuParts parts)
    {
        var settings = new Sample();
        using var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = NewTitle(), ErrorDialog = ErrorDialog.Never, MenuParts = parts });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        app.Runtime!.Interaction.ResetRequested = null;
        settings.Fov = 120;
        app.Setup.Changes.CheckAndSettle(ChangeReason.User);
        Frame(frame);
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, true);
        io.AddKeyEvent(ImGuiKey.Z, true);
        Frame(frame);
        io.AddKeyEvent(ImGuiKey.Z, false);
        io.AddKeyEvent(ImGuiKey.ModCtrl, false);
        Frame(frame);
        return settings.Fov;
    }

    // ── Validation ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(0.4f, 100)]
    [InlineData(61f, 100)]
    [InlineData(3.5f, 49)]
    [InlineData(3.5f, 201)]
    public void Start_values_out_of_range_are_refused(float seconds, int scale) =>
        Assert.Throws<InvalidOperationException>(() =>
            new LaniakeaOptions { NotificationSeconds = seconds, UiScale = scale }.Validate());

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_themes_folder_or_log_file_is_refused(string empty)
    {
        Assert.Contains("ThemesFolder can't be empty", Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { ThemesFolder = empty }.Validate()).Message);
        Assert.Contains("LogFile can't be empty", Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { LogFile = empty }.Validate()).Message);
    }

    [Fact]
    public void Unknown_flags_are_refused()
    {
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { MenuParts = (MenuParts)128 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { ThemePageParts = (ThemePageParts)64 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { NotificationCorner = (ScreenCorner)9 }.Validate());
    }

    [Fact]
    public void Without_single_instance_a_second_copy_starts()
    {
        var title = NewTitle();
        using var running = SingleInstance.TryClaim(title); // another copy of this app holds the lock
        Assert.NotNull(running);

        var locked = new AppLifecycle(new object(), title);
        Assert.Contains("already running", Assert.Throws<InvalidOperationException>(locked.Begin).Message);

        var free = new AppLifecycle(new object(), title, singleInstance: false);
        free.Begin();
        free.Abandon();
    }
}
