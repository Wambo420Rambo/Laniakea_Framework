using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Fixes from the first Windows run: window order, closing panels, typed colour codes, sharp scaled text.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class FixesTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-fixes-{Guid.NewGuid():N}");

    public FixesTests()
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

    private LaniakeaApp<Sample> App() => LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
    {
        Title = "fixes-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    });

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Click(LaniakeaFrame frame, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(frame);
        io.AddMouseButtonEvent(0, true);
        Frame(frame);
        io.AddMouseButtonEvent(0, false);
        Frame(frame);
    }

    private static Vector2 CloseButton(Panel panel) =>
        new(panel.Position.X + panel.Size.X - 13f, panel.Position.Y + 13f);

    [Fact]
    public void A_closable_panel_closes_with_its_cross_and_says_so()
    {
        var app = App();
        var closed = 0;
        var panel = app.Panels.Add("Tools", _ => { }, new Vector2(40, 40), new Vector2(240, 160));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        Click(frame, CloseButton(panel));
        Assert.True(panel.Visible); // not closable: no cross

        panel.Closable = true;
        panel.Closed = () => closed++;
        Click(frame, CloseButton(panel));
        Assert.False(panel.Visible);
        Assert.Equal(1, closed);
        app.Dispose();
    }

    [Fact]
    public void A_panel_under_the_menu_comes_to_the_front_when_raised_or_clicked()
    {
        var app = App();
        // Centred like the menu: the menu, drawn later, starts on top of it.
        var under = app.Panels.Add("Under", _ => { }, new Vector2(860, 480), new Vector2(240, 160));
        under.Closable = true;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Click(frame, CloseButton(under));
        Assert.True(under.Visible); // the click went to the menu

        under.BringToFront();
        Frame(frame);
        Click(frame, CloseButton(under));
        Assert.False(under.Visible);

        // Showing it again brings it to the front by itself.
        under.Visible = true;
        Frame(frame);
        Click(frame, CloseButton(under));
        Assert.False(under.Visible);
        app.Dispose();
    }

    [Fact]
    public void Clicking_a_panel_puts_it_above_the_one_it_overlaps()
    {
        var app = App();
        var back = app.Panels.Add("Back", _ => { }, new Vector2(40, 40), new Vector2(240, 160));
        var front = app.Panels.Add("Front", _ => { }, new Vector2(100, 40), new Vector2(240, 160));
        back.Closable = true;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Click(frame, CloseButton(back)); // covered by Front
        Assert.True(back.Visible);
        Click(frame, new Vector2(60, 150)); // an uncovered part of Back
        Click(frame, CloseButton(back));
        Assert.False(back.Visible);
        app.Dispose();
    }

    [Fact]
    public void Typing_a_colour_code_changes_the_colour_as_you_type()
    {
        var app = App();
        var colour = new Vector4(1, 0, 0, 0.5f);
        var panel = app.Panels.Add("Colours", ui => ui.Color("Accent", ref colour), new Vector2(40, 40), new Vector2(400, 120));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        var io = ImGui.GetIO();
        var field = FindHexBox(frame, panel);
        Click(frame, field);
        io.AddKeyEvent(ImGuiKey.ModCtrl, true);
        io.AddKeyEvent(ImGuiKey.A, true);
        Frame(frame);
        io.AddKeyEvent(ImGuiKey.A, false);
        io.AddKeyEvent(ImGuiKey.ModCtrl, false);
        io.AddInputCharactersUTF8("#3218FB");
        Frame(frame);
        Frame(frame);

        Assert.Equal("#3218FB", ColorControl.Hex(colour));
        Assert.Equal(0.5f, colour.W); // a six-digit code keeps the opacity

        io.AddInputCharactersUTF8("zz"); // not a colour: nothing changes
        Frame(frame);
        Assert.Equal("#3218FB", ColorControl.Hex(colour));
        app.Dispose();
    }

    // The hex box is the right part of the row's field; its row is the panel's first.
    private static Vector2 FindHexBox(LaniakeaFrame frame, Panel panel) =>
        new(panel.Position.X + panel.Size.X - 40f, panel.Position.Y + 26f + 6f + 15f);

    [Fact]
    public void Large_fonts_are_used_only_when_text_is_drawn_bigger()
    {
        var app = App();
        app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var body = Fonts.Get(TextStyle.Body);
        unsafe
        {
            // The built-in font has no large copy: it falls back to the normal one.
            Assert.True(Fonts.For(TextStyle.Body, 40f).NativePtr == body.NativePtr);
            Assert.True(Fonts.For(TextStyle.Body, 10f).NativePtr == body.NativePtr);
        }
        Assert.Equal(body.FontSize, Fonts.LayoutSize(body));
        app.Dispose();
    }

    private sealed class WithList
    {
        [Section("Waypoints")]
        [ListOf(typeof(Point), TitleFrom = nameof(Point.Name))] public List<Point> Points = [new() { Name = "A" }];
    }

    private sealed class Point
    {
        [Text] public string Name = "";
    }

    [Fact]
    public void A_list_sits_under_its_card_heading_instead_of_on_it()
    {
        var setup = Laniakea.Builtin.MenuSetup.Build(new WithList(), new LaniakeaOptions());
        var section = setup.Model.Pages.SelectMany(p => p.Sections).Single(s => s.Title == "Waypoints");
        Assert.True(Laniakea.Layout.SectionCard.CanFold(section)); // folds by its heading: the list is not on the heading line
    }

    [Fact]
    public void Notifications_use_the_dragged_place_only_when_the_position_is_custom()
    {
        var display = new Vector2(1920, 1080);
        Laniakea.Host.Notifications.Corner = ScreenCorner.Custom;
        var custom = Laniakea.Host.Notifications.CornerAnchor(display);
        Assert.True(custom.X > 1800f && custom.Y > 1000f); // starts bottom-right until dragged
        Laniakea.Host.Notifications.Corner = ScreenCorner.TopLeft;
        Assert.True(Laniakea.Host.Notifications.CornerAnchor(display).X < 100f);
        Laniakea.Host.Notifications.Corner = ScreenCorner.BottomRight;
    }
}
