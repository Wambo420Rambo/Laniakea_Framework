using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Layout;
using Laniakea.Overlay;
using Laniakea.Rendering;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class NavigationTests : IDisposable
{
    private readonly Host.LaniakeaContext _app = new();
    private readonly IntPtr _context = ImGui.CreateContext();
    private readonly Rect _box = new(25, 30, 200, 36);
    private readonly Interaction _input;
    private static ImGuiIOPtr Io => ImGui.GetIO();

    public NavigationTests()
    {
        _app.KeyboardNavigationRequested = true;
        _app.CaptureKeyboardNavigation();
        _app.MakeCurrent();
        _input = new Interaction(Key.Insert, Key.End, _app);
        ImGui.SetCurrentContext(_context);
        var io = Io;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard | ImGuiConfigFlags.NavEnableGamepad;
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        io.Fonts.AddFontDefault();
        io.Fonts.Build();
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
        ImGui.SetNextWindowSize(new Vector2(400, 200));
        ImGui.Begin("Input", ImGuiWindowFlags.NoDecoration);
        draw();
        ImGui.End();
        ImGui.Render();
    }

    [Fact]
    public void Confirmed_action_requires_two_complete_clicks()
    {
        Fonts.UseBuiltIn();
        var control = new ButtonControl("Remove", false, true);
        var runs = 0;
        var interaction = new Interaction(Key.Insert, Key.End, _app);
        _app.ButtonPressed = _ => runs++;
        void Draw()
        {
            var context = new ControlContext(new Painter(ImGui.GetWindowDrawList()), Themes.Dark,
                _box, "remove", interaction, _box);
            control.Draw(context, null);
        }
        Io.AddMousePosEvent(40, 42);
        Frame(Draw);
        Frame(Draw);
        void Mouse(bool down)
        {
            Io.AddMouseButtonEvent(0, down);
            Frame(Draw);
        }
        Mouse(true);
        Mouse(false);
        Assert.Equal(0, runs);
        Mouse(true);
        Assert.Equal(0, runs);
        Mouse(false);
        Assert.Equal(1, runs);
    }

    [Fact]
    public void Destructive_press_requires_release_inside_the_original_button()
    {
        var count = 0;
        void Draw()
        {
            if (Interact.Released("Delete", _box, _box, out _)) count++;
        }
        Io.AddMousePosEvent(40, 42);
        Frame(Draw);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        Assert.Equal(0, count);
        Io.AddMousePosEvent(300, 150);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Assert.Equal(0, count);
        Io.AddMousePosEvent(40, 42);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Focused_button_activates_once_without_a_mouse(bool controller)
    {
        var gamepad = new GamepadInput();
        var count = 0;
        void Draw()
        {
            if (Interact.Clicked("Toggle", _box, _box, out _)) count++;
        }
        gamepad.Feed(true, 0x1000); // Already held when the overlay first appears.
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, false);
        Frame(Draw);
        Assert.True(Io.NavVisible, $"nav active={Io.NavActive}");
        gamepad.Feed(true, 0);
        Frame(Draw);
        Assert.Equal(0, count);
        if (controller) gamepad.Feed(true, 0x1000);
        else Io.AddKeyEvent(ImGuiKey.Space, true);
        Frame(Draw);
        Frame(Draw);
        gamepad.Feed(false, 0);
        Io.AddKeyEvent(ImGuiKey.Space, false);
        Frame(Draw);
        Assert.False(ImGui.IsKeyDown(ImGuiKey.GamepadFaceDown));
        Assert.Equal(1, count);
    }

    [Fact]
    public void Slider_track_and_long_pages_work_without_pointer_input()
    {
        var area = new ScrollArea(new Skin(Themes.Dark));
        var slider = new FloatSliderControl(new SliderRange(0, 10, 2, null, ""));
        var value = 2f;
        void Draw()
        {
            var c = new ControlContext(new Painter(ImGui.GetWindowDrawList()), Themes.Dark, _box, "Slider", _input, _box);
            slider.Draw(c, ref value);
            area.Update(_box, 900, true, pageKeys: true);
        }
        Fonts.UseBuiltIn();
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, false);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.KeypadAdd, true);
        Frame(Draw);
        Assert.Equal(4f, value);
        Io.AddKeyEvent(ImGuiKey.PageDown, true);
        Frame(Draw);
        Assert.InRange(area.Offset, 30, 35);
    }

    [Fact]
    public void Default_muted_text_meets_minimum_contrast_on_cards_and_sidebar()
    {
        static double Linear(float s) => s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        static double L(Vector4 rgb) => .2126 * Linear(rgb.X) + .7152 * Linear(rgb.Y) + .0722 * Linear(rgb.Z);
        var t = Themes.Dark;
        foreach (var background in new[] { t.Surface, t.Sidebar })
            Assert.True((L(t.Ink3) + .05) / (L(background) + .05) >= 4.5);
    }
}
