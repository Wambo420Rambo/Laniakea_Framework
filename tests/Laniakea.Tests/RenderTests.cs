using System.Numerics;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Tests;

/// <summary>
/// Draws real ImGui frames with no window or GPU (ImGui.NET's native library
/// runs here too): every page of the sample, then every popup. A crash or
/// ImGui error in any drawing code fails here instead of on the user's PC.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)] // one ImGui context per process: these tests don't run in parallel
public sealed class RenderTests : IDisposable
{
    private readonly IntPtr _context;
    private readonly MenuSetup _setup;
    private readonly MenuModel _model;
    private readonly Interaction _interaction = new(Key.Insert, Key.Delete);
    private readonly MenuWindow _menu;
    private readonly SettingsFile _file;

    public RenderTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();

        var options = new LaniakeaOptions { Theme = SampleTheme.Value, ConfigsFolder = Path.Combine(Path.GetTempPath(), "laniakea-render-configs"), ConfigsPage = true, ThemePage = true };
        _setup = MenuSetup.Build(new global::Settings(), options);
        _model = _setup.Model;
        _file = new SettingsFile(_model, null, null);
        _menu = new MenuWindow(_model, options, _interaction, _file, _setup.Skin);
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    private void Frame() => Frame(_menu);

    private void Frame(MenuWindow menu)
    {
        ImGui.NewFrame();
        _setup.Pages?.Apply(_setup.Skin);
        menu.Draw();
        ImGui.Render();
    }

    [Theory]
    [InlineData(1f, 1)]
    [InlineData(1.25f, 1)]
    [InlineData(1.3333334f, 1)]
    [InlineData(1.5f, 2)]
    public unsafe void Text_runs_move_by_whole_screen_pixels(float scale, int pixels)
    {
        ImGui.GetIO().DisplaySize = new Vector2(2560, 1440);
        ImGui.NewFrame();
        var list = ImGui.GetForegroundDrawList();
        var painter = new Painter(list);
        var height = Painter.Measure(TextStyle.Caption, "Hi").Y;
        var start = list.VtxBuffer.Size;
        int middle;
        UiScale.Begin(new Vector2(100, 100), scale);
        try
        {
            UiScale.Track(list);
            painter.Text(TextStyle.Caption, new Rect(100, 100, 80, height), "Hi", Vector4.One);
            middle = list.VtxBuffer.Size;
            painter.Text(TextStyle.Caption, new Rect(101, 101, 80, height), "Hi", Vector4.One);
        }
        finally { UiScale.End(); }
        ImGui.Render();

        Assert.True(middle > start);
        Assert.Equal(middle - start, list.VtxBuffer.Size - middle);
        var vertices = (ImDrawVert*)list.VtxBuffer.Data;
        for (var i = 0; i < middle - start; i++)
        {
            var a = vertices[start + i];
            var b = vertices[middle + i];
            Assert.Equal(a.uv, b.uv);
            Assert.Equal((float)pixels, b.pos.X - a.pos.X, 3);
            Assert.Equal((float)pixels, b.pos.Y - a.pos.Y, 3);
        }
    }

    // Below 100 % a one-unit line is less than a pixel: rounding must not make it vanish.
    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.6666667f)]
    [InlineData(0.9f)]
    [InlineData(1.25f)]
    public unsafe void A_thin_square_fill_never_disappears_when_scaled(float scale)
    {
        ImGui.NewFrame();
        var list = ImGui.GetForegroundDrawList();
        var painter = new Painter(list);
        var start = list.VtxBuffer.Size;
        const int Steps = 40;
        UiScale.Begin(new Vector2(100, 100), scale);
        try
        {
            UiScale.Track(list);
            for (var i = 0; i < Steps; i++)
            {
                painter.Fill(new Rect(110 + i * 0.35f, 110, 1, 40), Vector4.One);
                painter.Fill(new Rect(110, 110 + i * 0.35f, 40, 1), Vector4.One);
            }
        }
        finally { UiScale.End(); }
        ImGui.Render();

        Assert.Equal(start + Steps * 2 * 4, list.VtxBuffer.Size);
        var vertices = (ImDrawVert*)list.VtxBuffer.Data;
        for (var i = start; i < list.VtxBuffer.Size; i += 4)
        {
            var size = vertices[i + 2].pos - vertices[i].pos; // opposite corners
            Assert.InRange(MathF.Min(size.X, size.Y), 0.99f, 2.01f);
            Assert.Equal(MathF.Round(vertices[i].pos.X), vertices[i].pos.X, 2);
            Assert.Equal(MathF.Round(vertices[i].pos.Y), vertices[i].pos.Y, 2);
        }
    }

    [Fact]
    public void The_scale_snaps_in_once_the_mouse_is_let_go()
    {
        var io = ImGui.GetIO();
        Frame();
        io.AddMouseButtonEvent(0, true);
        Frame();
        _setup.Pages!.Scale = 120;
        Frame();
        Frame();
        Assert.Equal(1f, _menu.Scale);

        io.AddMouseButtonEvent(0, false);
        Frame();
        Frame();
        Assert.Equal(1.2f, _menu.Scale, 3);
    }

    [Fact]
    public void With_live_scale_it_changes_while_dragging_and_reads_the_mouse_at_the_start_scale()
    {
        var options = new LaniakeaOptions { Theme = SampleTheme.Value, LiveScale = true, ConfigsFolder = Path.Combine(Path.GetTempPath(), "laniakea-render-configs"), ConfigsPage = true, ThemePage = true };
        var live = new MenuWindow(_model, options, _interaction, new SettingsFile(_model, null, null), _setup.Skin);
        var io = ImGui.GetIO();
        void LiveFrame() { ImGui.NewFrame(); _setup.Pages?.Apply(_setup.Skin); live.Draw(); ImGui.Render(); }

        LiveFrame();
        io.AddMouseButtonEvent(0, true);
        LiveFrame();
        _setup.Pages!.Scale = 120;
        LiveFrame();
        Assert.Equal(1.2f, live.Scale, 3);
        io.AddMouseButtonEvent(0, false);

        // Drawn at 2x but read at 1x: the mouse is left where it is.
        ImGui.NewFrame();
        io.MousePos = new Vector2(500, 300);
        UiScale.Begin(new Vector2(100, 100), 2f, mouseScale: 1f);
        Assert.Equal(new Vector2(500, 300), io.MousePos);
        UiScale.End();
        UiScale.Begin(new Vector2(100, 100), 2f);
        Assert.Equal(new Vector2(300, 200), io.MousePos);
        UiScale.End();
        ImGui.Render();
    }

    [Fact]
    public void The_menu_grows_with_the_screen_resolution()
    {
        Frame();
        Assert.Equal(1f, _menu.Scale); // designed for 1080 px

        ImGui.GetIO().DisplaySize = new Vector2(2560, 1440);
        Frame();
        Frame();
        Assert.Equal(1440f / 1080f, _menu.Scale, 3);

        _setup.Pages!.Scale = 90; // the UI scale goes on top
        Frame();
        Frame();
        Assert.Equal(1440f / 1080f * 0.9f, _menu.Scale, 3);
        ImGui.GetIO().DisplaySize = new Vector2(1920, 1080);
    }

    [Fact]
    public void Dragging_the_corner_resizes_the_menu_and_a_double_click_resets_it()
    {
        var io = ImGui.GetIO();
        Frame();
        var before = _menu.ScreenBounds;
        var corner = new Vector2(before.Right - 6, before.Bottom - 6);

        io.AddMousePosEvent(corner.X, corner.Y);
        Frame();
        io.AddMouseButtonEvent(0, true);
        Frame();
        io.AddMousePosEvent(corner.X + 60, corner.Y + 40);
        Frame();
        io.AddMouseButtonEvent(0, false);
        Frame();
        Frame();

        var after = _menu.ScreenBounds;
        Assert.Equal(before.W + 60, after.W, 0);
        Assert.Equal(before.H + 40, after.H, 0);
        Assert.Equal(new Vector2(before.W + 60, before.H + 40), _file.WindowSize);

        // Double-click the corner: back to the theme's size.
        corner = new Vector2(after.Right - 6, after.Bottom - 6);
        io.AddMousePosEvent(corner.X, corner.Y);
        Frame();
        for (var i = 0; i < 2; i++)
        {
            io.AddMouseButtonEvent(0, true);
            Frame();
            io.AddMouseButtonEvent(0, false);
            Frame();
        }
        Frame();
        Assert.Null(_file.WindowSize);
        Assert.Equal(before.W, _menu.ScreenBounds.W, 0);
    }

    [Fact]
    public void The_menu_position_is_saved_on_drag_end_and_survives_a_restart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"laniakea-position-{Guid.NewGuid():N}.json");
        try
        {
            var options = new LaniakeaOptions { Title = "position", AutoSave = false, ConfigsPage = false, ThemePage = false };
            var first = new SettingsFile(_model, path, null);
            var menu = new MenuWindow(_model, options, new Interaction(Key.Insert, Key.Delete), first, _setup.Skin);
            var io = ImGui.GetIO();
            Frame(menu);
            var start = menu.ScreenBounds;
            var strip = new Vector2(start.X + 120, start.Y + 10);

            io.AddMousePosEvent(strip.X, strip.Y);
            Frame(menu);
            io.AddMouseButtonEvent(0, true);
            Frame(menu);
            io.AddMousePosEvent(strip.X + 40, strip.Y + 30);
            Frame(menu);
            io.AddMouseButtonEvent(0, false);
            Frame(menu);
            Frame(menu);

            var moved = new Vector2(start.X + 40, start.Y + 30);
            Assert.Equal(moved, menu.ScreenBounds.Min);
            Assert.Equal(moved, first.WindowPosition);

            // Close and start again from the file.
            Assert.True(first.Save());
            var second = new SettingsFile(_model, path, null);
            second.Load();
            Assert.Equal(moved, second.WindowPosition);

            var restored = new MenuWindow(_model, options, new Interaction(Key.Insert, Key.Delete), second, _setup.Skin);
            Frame(restored);
            Assert.Equal(moved, restored.ScreenBounds.Min);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Theory]
    [InlineData(1920, 1080, 1f)]
    [InlineData(2560, 1440, 1440f / 1080f)]
    public void The_menu_is_centred_and_entirely_on_screen_at_1080p_and_1440p(int width, int height, float scale)
    {
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(width, height);
        Frame();
        Frame();

        var bounds = _menu.ScreenBounds;
        Assert.Equal(scale, _menu.Scale, 3);
        Assert.Equal((width - bounds.W) / 2f, bounds.X, 0); // whole-pixel placement
        Assert.Equal((height - bounds.H) / 2f, bounds.Y, 0);
        Assert.InRange(bounds.X, 0f, width);
        Assert.InRange(bounds.X + bounds.W, 0f, width + 1f);
        Assert.InRange(bounds.Y, 0f, height);
        Assert.InRange(bounds.Y + bounds.H, 0f, height + 1f);
        io.DisplaySize = new Vector2(1920, 1080);
    }

    [Fact]
    public void The_scale_never_makes_the_menu_bigger_than_the_screen()
    {
        _setup.Pages!.Scale = 150;
        Frame();
        Frame();
        Assert.Equal(1080f / SampleTheme.Value.WindowHeight, _menu.Scale, 3);
    }

    [Fact]
    public void Every_page_draws()
    {
        foreach (var page in _model.Pages)
        {
            _menu.ShowPage(page);
            Frame();
            Frame();
            Assert.True(ImGui.GetDrawData().TotalVtxCount > 0, page.Name);
        }
    }

    [Fact]
    public void Every_popup_draws_and_stays_open()
    {
        foreach (var page in _model.Pages)
        {
            _menu.ShowPage(page);
            foreach (var (section, row) in page.Sections.SelectMany(s => s.AllRows.Select(r => (s, r))))
            {
                if (row.Parent is { } parent) parent.Expanded = true;
                section.Collapsed = false;
                _menu.ShowPage(page, section.Tab);
                Frame();
                var id = "##row." + row.Id;
                _interaction.OpenPopup(id, ImGui.GetFrameCount());
                Frame();
                Frame();
                // Only controls with a popup keep it open (dropdowns, colours, the profile chip); the rest close it.
                if (row.Control is DropdownControl or ColorControl or TextListControl || row.Control.GetType().Name.Contains("Dropdown"))
                    Assert.True(_interaction.PopupOwner == id, $"{page.Name}: {row.Label}");
                _interaction.ClosePopup();
            }
        }
    }

    [Fact]
    public void A_folded_card_is_just_its_heading()
    {
        var page = _model.Pages.First(p => p.Sections.Any(s => s.Title == "Indicators"));
        var card = page.Sections.First(s => s.Title == "Indicators");
        Assert.True(card.Collapsed); // [Section(Collapsed = true)]
        var cards = new Laniakea.Layout.SectionCard(_setup.Skin, _interaction);
        var folded = cards.Height(card);
        Assert.Empty(Laniakea.Layout.SectionCard.Shown(card));

        card.Collapsed = false;
        Assert.True(cards.Height(card) > folded + 50);
        Assert.NotEmpty(Laniakea.Layout.SectionCard.Shown(card));
    }

    [Fact]
    public void Every_page_draws_with_every_option_open_and_at_125_percent()
    {
        foreach (var row in _model.AllRows) row.Expanded = true;
        _setup.Pages!.Scale = 125;
        foreach (var page in _model.Pages)
            foreach (var tab in page.Tabs.DefaultIfEmpty())
            {
                _menu.ShowPage(page, tab);
                Frame();
                Frame();
                Assert.True(ImGui.GetDrawData().TotalVtxCount > 0, page.Name);
            }
        Assert.Equal(1f, UiScale.Value); // scaling ends with the menu
    }

    [Fact]
    public void Includes_laniakeas_own_pages() =>
        Assert.Equal(["Configs", "Theme"], _model.Pages.Where(p => p.Group == "Settings" && p.Name != "Profile").Select(p => p.Name));
}
