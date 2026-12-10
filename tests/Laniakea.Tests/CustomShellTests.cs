using System.Numerics;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Input;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

/// <summary>The developer's own sidebar and layout (DrawSidebar, DrawLayout) and the theme set from code, on real ImGui frames.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class CustomShellTests : IDisposable
{
    public sealed class Sample
    {
        [Page("First")] [Section("One")] [Toggle] public bool On;

        [Page("Second")]
        [Tab("Left")] [Section("Two")] [Toggle] public bool Left;
        [Tab("Right")] [Section("Three")] [Toggle] public bool Right;
    }

    private readonly IntPtr _context;

    public CustomShellTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    private sealed record Menu(MenuWindow Window, MenuSetup Setup, Interaction Interaction)
    {
        public int Faults => Setup.Context.Faults.Count;
    }

    private static Menu Build(LaniakeaOptions options)
    {
        options.Validate();
        var setup = MenuSetup.Build(new Sample(), options);
        setup.Context.MakeCurrent();
        Fonts.UseBuiltIn(); // fonts belong to the app's context
        var interaction = new Interaction(Key.Insert, Key.Delete);
        return new Menu(new MenuWindow(setup.Model, options, interaction, new SettingsFile(setup.Model, null, null), setup.Skin), setup, interaction);
    }

    private static void Frame(Menu menu)
    {
        ImGui.NewFrame();
        menu.Interaction.BeginFrame();
        menu.Setup.Pages?.Apply(menu.Setup.Skin);
        menu.Window.Draw();
        menu.Interaction.EndFrame();
        ImGui.Render();
    }

    private static void Click(Menu menu, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(menu);
        Frame(menu);
        io.AddMouseButtonEvent(0, true);
        Frame(menu);
        io.AddMouseButtonEvent(0, false);
        Frame(menu);
    }

    private static Rect Row(MenuShell shell, int index) => new(shell.Area.X + 10, shell.Area.Y + 60 + index * 40, 150, 32);

    private static void PageRows(MenuShell shell)
    {
        for (var i = 0; i < shell.Pages.Count; i++)
            if (shell.Clicked(Row(shell, i), shell.Pages[i].Name, out _)) shell.Open(shell.Pages[i]);
    }

    [Fact]
    public void A_custom_sidebar_gets_the_sidebar_and_switches_pages()
    {
        Rect area = default, second = default;
        string? open = null;
        var menu = Build(new LaniakeaOptions
        {
            DrawSidebar = shell =>
            {
                (area, second) = (shell.Area, Row(shell, 1));
                PageRows(shell);
                open = shell.Page.Name;
                Assert.Same(shell.Pages.Single(page => page.Name == open), shell.Page);
            },
        });
        Frame(menu);
        Assert.Equal(new Theme().SidebarWidth, area.W);
        Assert.Equal(menu.Window.ScreenBounds.H, area.H);
        Assert.Equal("First", open);

        Click(menu, second.Center);
        Assert.Equal("Second", open);
        Assert.Equal(2, menu.Window.TabRects.Count); // the standard top bar follows
        Assert.Equal(0, menu.Faults);
    }

    [Fact]
    public void An_open_popup_blocks_clicks_in_a_custom_sidebar()
    {
        Rect second = default;
        var menu = Build(new LaniakeaOptions { DrawSidebar = shell => { second = Row(shell, 1); PageRows(shell); } });
        Frame(menu);
        var io = ImGui.GetIO();
        io.AddMousePosEvent(second.Center.X, second.Center.Y);
        Frame(menu);
        io.AddMouseButtonEvent(0, true);
        ImGui.NewFrame();
        menu.Interaction.BeginFrame();
        menu.Interaction.OpenPopup("test", ImGui.GetFrameCount());
        menu.Window.Draw();
        ImGui.Render();
        io.AddMouseButtonEvent(0, false);
        Assert.Equal("First", menu.Window.CurrentPage.Name);
    }

    [Fact]
    public void A_layout_places_the_parts_and_its_drawing_on_the_drag_strip_is_clickable()
    {
        Rect area = default;
        var drawn = 0;
        var menu = Build(new LaniakeaOptions
        {
            DrawLayout = shell =>
            {
                area = shell.Area;
                // Navigation along the top edge, where the window is dragged too.
                for (var i = 0; i < shell.Pages.Count; i++)
                    if (shell.Clicked(new Rect(area.X + 20 + i * 100, area.Y + 10, 90, 30), shell.Pages[i].Name, out _))
                        shell.Open(shell.Pages[i], i == 1 ? "Right" : null);
                shell.Widgets("strip", new Rect(area.X, area.Bottom - 40, area.W, 40), ui => ui.Text("status"));
                shell.DrawPage(new Rect(area.X, area.Y + 56, area.W, area.H - 96));
                if (shell.Tab == "Right") drawn++;
            },
        });
        Frame(menu);
        Assert.Equal(menu.Window.ScreenBounds.Size, area.Size);
        var before = menu.Window.ScreenBounds.Min;

        Click(menu, new Vector2(area.X + 165, area.Y + 25));
        Assert.Equal("Second", menu.Window.CurrentPage.Name);
        Assert.True(drawn > 0);
        Assert.Equal(before, menu.Window.ScreenBounds.Min); // the click didn't drag the window
        Assert.Equal(0, menu.Faults);
    }

    [Fact]
    public void The_standard_parts_work_inside_a_layout()
    {
        var menu = Build(new LaniakeaOptions
        {
            DrawLayout = shell =>
            {
                var a = shell.Area;
                shell.DrawSidebar(a with { W = 192 });
                shell.DrawTopBar(new Rect(a.X + 192, a.Y, a.W - 192, 56));
                shell.DrawPage(new Rect(a.X + 192, a.Y + 56, a.W - 192, a.H - 56));
            },
        });
        Frame(menu);
        Frame(menu);
        Assert.Equal(0, menu.Faults);
        Assert.True(ImGui.GetDrawData().TotalVtxCount > 0);
    }

    [Fact]
    public void A_shell_that_throws_is_reported_and_the_standard_frame_stands_in_until_the_menu_reopens()
    {
        var calls = 0;
        var menu = Build(new LaniakeaOptions
        {
            DrawLayout = shell =>
            {
                calls++;
                shell.Painter.PushClip(shell.Area); // left open by the error
                throw new InvalidOperationException("boom");
            },
        });
        Frame(menu);
        Frame(menu);
        Frame(menu);
        Assert.Equal(1, calls);
        Assert.Equal(1, menu.Faults);

        menu.Window.Hide();
        menu.Window.Show();
        Frame(menu);
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData("page in a sidebar")]
    [InlineData("top bar in a sidebar")]
    [InlineData("search twice")]
    [InlineData("unknown tab")]
    public void Misuse_is_reported(string what)
    {
        var menu = Build(new LaniakeaOptions
        {
            DrawSidebar = shell =>
            {
                switch (what)
                {
                    case "page in a sidebar": shell.DrawPage(shell.Area); break;
                    case "top bar in a sidebar": shell.DrawTopBar(shell.Area); break;
                    case "unknown tab": shell.Open(shell.Page, "Nowhere"); break;
                    default:
                        shell.DrawSidebar(shell.Area); // has the search
                        shell.DrawSearch(shell.Area, shell.Area);
                        break;
                }
            },
        });
        Frame(menu);
        Assert.Equal(1, menu.Faults);
    }

    [Fact]
    public void The_shell_is_only_usable_while_it_draws()
    {
        MenuShell? kept = null;
        var menu = Build(new LaniakeaOptions { DrawSidebar = shell => kept = shell });
        Frame(menu);
        Assert.Throws<InvalidOperationException>(() => kept!.Painter);
        Assert.Throws<InvalidOperationException>(() => kept!.Clicked(default, "x", out _));
        Assert.Throws<InvalidOperationException>(() => kept!.Open(kept!.Page));
    }

    [Fact]
    public void A_body_that_leaves_a_clip_open_is_balanced_again()
    {
        var (before, after) = (-1, -1);
        var menu = Build(new LaniakeaOptions
        {
            DrawSidebar = shell =>
            {
                var painter = shell.Painter;
                before = painter.ClipDepth;
                var ui = new Ui(new Skin(new Theme()), new Interaction(Key.Insert, Key.Delete), "test");
                Faults.Body(painter, _ => painter.PushClip(new Rect(0f, 0f, 10f, 10f)), ui, "Test", "body");
                after = painter.ClipDepth;
            },
        });
        Frame(menu);
        Assert.NotEqual(-1, before);
        Assert.Equal(before, after);
    }

    [Fact]
    public void Hide_and_unload_do_what_the_standard_buttons_do()
    {
        var unload = false;
        var menu = Build(new LaniakeaOptions
        {
            DrawSidebar = shell =>
            {
                if (unload) shell.Unload();
                else shell.Hide();
            },
        });
        Frame(menu);
        Assert.False(menu.Window.Visible);
        Assert.False(menu.Window.UnloadRequested);

        unload = true;
        menu.Window.Show();
        Frame(menu);
        Assert.True(menu.Window.UnloadRequested);
    }

    [Fact]
    public void A_sidebar_and_a_layout_together_are_refused()
    {
        var options = new LaniakeaOptions { DrawSidebar = _ => { }, DrawLayout = _ => { } };
        Assert.Contains("DrawSidebar and DrawLayout", Assert.Throws<InvalidOperationException>(options.Validate).Message);
    }

    [Fact]
    public void The_theme_can_change_while_the_menu_exists()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions());
        var blue = new Theme().WithAccent(Theme.Rgb(0x0000FF));
        app.Theme = blue;
        Assert.Same(blue, app.Theme);
        Assert.Same(blue, app.Setup.Skin.Theme);
        Assert.Throws<ArgumentNullException>(() => app.Theme = null!);
    }

    [Fact]
    public void With_the_theme_page_the_users_choice_wins_over_a_theme_from_code()
    {
        using var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions { ThemePage = true });
        var pages = app.Setup.Pages!;
        var skin = app.Setup.Skin;
        pages.Apply(skin);

        var blue = new Theme().WithAccent(Theme.Rgb(0x0000FF));
        app.Theme = blue;
        pages.Apply(skin);
        Assert.Equal(blue.Accent, skin.Theme.Accent);

        pages.Accent = Theme.Rgb(0x00FF00); // the user's own accent
        app.Theme = new Theme().WithAccent(Theme.Rgb(0xFF0000));
        pages.Apply(skin);
        Assert.Equal(Theme.Rgb(0x00FF00), skin.Theme.Accent);

        pages.Preset = "Midnight"; // the user's own preset
        pages.Apply(skin);
        var midnight = skin.Theme.Accent;
        app.Theme = blue;
        pages.Apply(skin);
        Assert.Equal(midnight, skin.Theme.Accent);
    }
}
