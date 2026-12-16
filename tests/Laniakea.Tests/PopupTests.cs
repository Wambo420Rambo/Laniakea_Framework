using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Popups scroll, clamp to the screen and take Up/Down/Enter/Esc.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class PopupTests : IDisposable
{
    [Flags]
    public enum Many { None = 0, A = 1, B = 2, C = 4, D = 8, E = 16, F = 32 }

    private readonly IntPtr _context;
    private readonly Host.LaniakeaContext _app = new();
    private readonly Interaction _interaction;
    private readonly Theme _theme = new();

    public PopupTests()
    {
        _app.KeyboardNavigationRequested = true;
        _app.CaptureKeyboardNavigation();
        _app.MakeCurrent();
        _interaction = new Interaction(Key.Insert, Key.End, _app);
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
    }

    public void Dispose()
    {
        _app.ReleaseCurrent();
        ImGui.DestroyContext(_context);
    }

    private void Frame(Action draw)
    {
        ImGui.NewFrame();
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(ImGui.GetIO().DisplaySize);
        ImGui.Begin("popups", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);
        try
        {
            draw();
        }
        finally
        {
            ImGui.End();
            ImGui.Render();
        }
    }

    private ControlContext Context(Rect bounds, string id) =>
        new(new Painter(ImGui.GetWindowDrawList()), _theme, bounds, id, _interaction,
            new Rect(0f, 0f, ImGui.GetIO().DisplaySize.X, ImGui.GetIO().DisplaySize.Y));

    private void Click(Action draw, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(draw);
        io.AddMouseButtonEvent(0, true);
        Frame(draw);
        io.AddMouseButtonEvent(0, false);
        Frame(draw);
    }

    private void Send(Action draw, ImGuiKey key)
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(key, true);
        Frame(draw);
        io.AddKeyEvent(key, false);
        Frame(draw);
    }

    [Fact]
    public void A_fifty_option_dropdown_is_reachable_by_keyboard_and_wraps()
    {
        var options = Enumerable.Range(0, 50).Select(i => $"Option {i}").ToArray();
        var control = new DropdownControl(options);
        var selected = 0;
        var bounds = new Rect(10f, 10f, 300f, 26f);
        void Draw() => control.Draw(Context(bounds, "##dd"), ref selected);

        Frame(Draw);
        Click(Draw, new Vector2(200f, 23f));
        Assert.True(_interaction.PopupOpen);

        Send(Draw, ImGuiKey.UpArrow); // 0 wraps to the last
        Assert.Equal(49, selected);
        Send(Draw, ImGuiKey.Enter);
        Assert.False(_interaction.PopupOpen);
        Assert.Equal(49, selected);

        Click(Draw, new Vector2(200f, 23f));
        Send(Draw, ImGuiKey.DownArrow); // the last wraps to the first
        Assert.Equal(0, selected);
        Send(Draw, ImGuiKey.Enter);
        Assert.Equal(0, selected);
        Assert.False(_interaction.PopupOpen);
    }

    [Fact]
    public void A_flags_popup_moves_the_highlight_and_toggles_with_enter_then_closes_with_esc()
    {
        var control = new FlagsDropdownControl<Many>(["A", "B", "C", "D", "E", "F"]);
        var value = Many.None;
        var bounds = new Rect(10f, 10f, 300f, 26f);
        void Draw() => control.Draw(Context(bounds, "##flags"), ref value);

        Frame(Draw);
        Click(Draw, new Vector2(200f, 23f));
        Send(Draw, ImGuiKey.DownArrow);
        Send(Draw, ImGuiKey.DownArrow); // the second flag: B
        Send(Draw, ImGuiKey.Enter);
        Assert.Equal(Many.B, value);
        Assert.True(_interaction.PopupOpen); // ticking keeps it open

        Send(Draw, ImGuiKey.Escape);
        Assert.False(_interaction.PopupOpen);
    }

    [Fact]
    public void A_text_list_popup_removes_the_highlighted_entry_with_enter()
    {
        var control = new TextListControl("name", 10, 32);
        var items = new List<string> { "Alice", "Bob", "Cleo" };
        var bounds = new Rect(10f, 10f, 300f, 26f);
        void Draw() => control.Draw(Context(bounds, "##names"), ref items);

        Frame(Draw);
        Click(Draw, new Vector2(200f, 23f));
        Send(Draw, ImGuiKey.DownArrow); // Bob
        Send(Draw, ImGuiKey.Enter);
        Assert.Equal(["Alice", "Cleo"], items);
        Send(Draw, ImGuiKey.Escape);
        Assert.False(_interaction.PopupOpen);
    }

    [Theory]
    [InlineData(1920, 1080, 1700, 1020)]
    [InlineData(2560, 1440, 2300, 1380)]
    public void A_popup_near_the_screen_edge_is_clamped_on_screen(int width, int height, float x, float y)
    {
        ImGui.GetIO().DisplaySize = new Vector2(width, height);
        var options = Enumerable.Range(0, 50).Select(i => $"Option {i}").ToArray();
        var control = new DropdownControl(options);
        var selected = 0;
        var bounds = new Rect(x, y, 158f, 26f);
        void Draw() => control.Draw(Context(bounds, "##edge"), ref selected);

        Frame(Draw);
        Click(Draw, new Vector2(x + 40f, y + 13f));
        Assert.True(_interaction.PopupOpen);

        var popup = _interaction.LastPopupBounds;
        var display = ImGui.GetIO().DisplaySize;
        Assert.True(popup.X >= 0f && popup.Y >= 0f, $"{popup} starts off screen at {display}.");
        Assert.True(popup.Right <= display.X + 0.5f && popup.Bottom <= display.Y + 0.5f,
            $"{popup} runs off {display}.");
        Assert.True(popup.H <= display.Y, "The popup is taller than the screen.");
    }
}
