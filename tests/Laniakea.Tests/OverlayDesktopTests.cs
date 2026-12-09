using System.Numerics;
using ImGuiNET;
using Laniakea.Overlay;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// The real-desktop half. Every test here creates a real
/// window and, where it can, starts the real overlay. They share one serialized
/// collection: focus is process-wide, so two of these must never run together.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
[Trait(TestCategories.Name, TestCategories.Windows)]
[Trait(TestCategories.Name, TestCategories.Desktop)]
public sealed class OverlayDesktopTests
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private static int _cursorX, _cursorY;

    private static LaniakeaOptions Options(string title, bool startHidden) => new()
    {
        Title = title,
        AutoSave = false,
        ConfigsPage = false,
        ThemePage = false,
        StartHidden = startHidden,
        MenuKey = Key.F8,
        PanicKey = Key.F9,
    };

    private static string Title(string name) => $"laniakea-{name}-{Guid.NewGuid():N}";

    private static IntPtr WaitForOverlay(string title)
    {
        IntPtr window = IntPtr.Zero;
        DesktopProbe.WaitFor(() =>
        {
            window = DesktopProbe.FindWindowByTitle(title, visibleOnly: true);
            return window != IntPtr.Zero;
        }, 5000);
        return window;
    }

    private static bool WaitForClosed(Task closed) => closed.Wait(TimeSpan.FromSeconds(8));

    private static void Stop(LaniakeaApp<Sample> app)
    {
        app.Stop();
        Assert.True(WaitForClosed(app.Closed), "The overlay did not close.");
    }

    [Fact]
    public void StartHidden_never_activates_without_a_target()
    {
        TestCategories.RequireDesktop();
        using var probe = new OverlayWindow("laniakea-probe");
        probe.Show();
        if (!DesktopProbe.Focus(probe.Handle))
            Assert.Skip("This desktop won't let the test put the probe window in front.");

        var title = Title("hidden");
        using var app = LaniakeaMenu.Create(new Sample(), Options(title, startHidden: true));
        try
        {
            app.Start();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        var overlay = WaitForOverlay(title);
        Assert.NotEqual(IntPtr.Zero, overlay);
        Thread.Sleep(300); // several frames with no target and no visible menu
        Assert.Equal(probe.Handle, DesktopProbe.GetForegroundWindow());
        Assert.True(Native.IsWindowVisible(overlay));

        Stop(app);
        Assert.Null(app.Error);
    }

    [Fact]
    public void Closing_a_no_target_menu_gives_the_keyboard_back()
    {
        TestCategories.RequireDesktop();
        using var probe = new OverlayWindow("laniakea-probe");
        probe.Show();
        if (!DesktopProbe.Focus(probe.Handle))
            Assert.Skip("This desktop won't let the test put the probe window in front.");

        var title = Title("focus");
        using var app = LaniakeaMenu.Create(new Sample(), Options(title, startHidden: true));
        try
        {
            app.Start();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        var overlay = WaitForOverlay(title);
        Assert.NotEqual(IntPtr.Zero, overlay);
        Thread.Sleep(150); // let the loop remember the probe as the foreground window
        DesktopProbe.GetCursorPos(out var saved);
        var screen = DesktopProbe.RectOf(overlay);
        DesktopProbe.SetCursorPos((int)(screen.X + screen.W / 2f), (int)(screen.Y + screen.H / 2f)); // the centred menu

        app.Visible = true; // the menu opens, without a target
        var clickable = DesktopProbe.WaitFor(() =>
            ((int)DesktopProbe.GetWindowLongPtr(overlay, Native.GWL_EXSTYLE) & Native.WS_EX_NOACTIVATE) == 0);
        Assert.True(clickable, $"The open menu stayed no-activate (style {DesktopProbe.GetWindowLongPtr(overlay, Native.GWL_EXSTYLE):X}).");
        DesktopProbe.Click(); // a real click into the menu activates it
        Assert.True(DesktopProbe.WaitForForeground(overlay), "The open menu didn't take the keyboard.");

        app.Visible = false; // closes: the probe must get its keyboard back
        var restored = DesktopProbe.WaitForForeground(probe.Handle);
        DesktopProbe.SetCursorPos(saved.X, saved.Y);
        Assert.True(restored, $"Expected the probe window in front, got {DesktopProbe.GetForegroundWindow():X}.");
        Stop(app);
    }

    [Fact]
    public void Click_through_when_closed_and_clickable_when_open()
    {
        TestCategories.RequireDesktop();
        using var window = new OverlayWindow("laniakea-style");
        window.Show(activate: false);
        Assert.True(window.Shown);

        var closed = (int)DesktopProbe.GetWindowLongPtr(window.Handle, Native.GWL_EXSTYLE);
        Assert.NotEqual(0, closed & Native.WS_EX_TRANSPARENT);
        Assert.NotEqual(0, closed & Native.WS_EX_NOACTIVATE);
        Assert.NotEqual(0, closed & Native.WS_EX_LAYERED);

        window.SetClickable(true);
        var open = (int)DesktopProbe.GetWindowLongPtr(window.Handle, Native.GWL_EXSTYLE);
        Assert.Equal(0, open & Native.WS_EX_TRANSPARENT);
        Assert.Equal(0, open & Native.WS_EX_NOACTIVATE);

        window.SetClickable(false);
        var again = (int)DesktopProbe.GetWindowLongPtr(window.Handle, Native.GWL_EXSTYLE);
        Assert.NotEqual(0, again & Native.WS_EX_TRANSPARENT);
        Assert.NotEqual(0, again & Native.WS_EX_NOACTIVATE);
    }

    [Fact]
    public void A_wheel_message_reaches_ImGui()
    {
        TestCategories.RequireWindows();
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(100, 100);
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
        using var window = new OverlayWindow("laniakea-wheel-message");
        window.Place(new Rect(0, 0, 100, 100));
        window.Input = new InputHandler(window.Handle);

        DesktopProbe.PostMessage(window.Handle, Native.WM_MOUSEWHEEL, (nint)(120 << 16), IntPtr.Zero);
        window.PumpMessages();
        ImGui.NewFrame();
        Assert.Equal(1f, io.MouseWheel);
        ImGui.Render();

        window.Input.Handle(Native.WM_MOUSEWHEEL, (UIntPtr)(uint)(120 << 16), IntPtr.Zero);
        ImGui.NewFrame();
        Assert.Equal(1f, io.MouseWheel);
        ImGui.Render();
        ImGui.DestroyContext(context);
    }

    [Fact]
    public void The_wheel_is_only_seen_while_the_overlay_takes_the_mouse()
    {
        TestCategories.RequireDesktop();
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(400, 300);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();

        DesktopProbe.GetCursorPos(out var saved);
        using var window = new OverlayWindow("laniakea-wheel");
        window.Place(new Rect(80, 80, 400, 300));
        window.SetClickable(false); // the state a hidden menu has
        var input = new InputHandler(window.Handle);
        window.Input = input;
        DesktopProbe.SetCursorPos(80 + 200, 80 + 150);

        float Frame()
        {
            ImGui.NewFrame();
            var wheel = io.MouseWheel;
            ImGui.Render();
            return wheel;
        }

        Frame();
        Assert.NotEqual(0, (int)DesktopProbe.GetWindowLongPtr(window.Handle, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT);

        // Click-through: Windows hands the wheel to the game under the cursor.
        DesktopProbe.Wheel(1);
        Thread.Sleep(100);
        window.PumpMessages();
        Assert.Equal(0f, Frame());

        // The menu takes the mouse: the overlay's window now gets the wheel message.
        window.SetClickable(true);
        input.Handle(Native.WM_MOUSEWHEEL, (UIntPtr)(uint)(120 << 16), IntPtr.Zero);
        var wheel = 0f;
        var api = 0f;
        for (var i = 0; i < 3 && wheel == 0f; i++) // ImGui may trickle queued input over frames
        {
            ImGui.NewFrame();
            if (io.MouseWheel != 0f) (wheel, api) = (io.MouseWheel, Mouse.Wheel);
            ImGui.Render();
        }

        Assert.Equal(1f, wheel);
        Assert.Equal(1f, api);

        DesktopProbe.SetCursorPos(saved.X, saved.Y);
        ImGui.DestroyContext(context);
    }

    [Fact]
    public void A_button_in_the_menu_receives_a_real_window_click()
    {
        TestCategories.RequireDesktop();
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(400, 300);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();

        DesktopProbe.GetCursorPos(out var saved);
        using var window = new OverlayWindow("laniakea-click");
        window.Place(new Rect(80, 80, 400, 300));
        window.SetClickable(true);
        var input = new InputHandler(window.Handle);
        window.Input = input;

        var clicks = 0;
        void Frame()
        {
            window.SetClickable(input.Update());
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(new Vector2(400, 300));
            ImGui.Begin("click", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);
            if (ImGui.Button("Click me", new Vector2(120, 40))) clicks++;
            ImGui.End();
            ImGui.Render();
        }

        Frame();
        Assert.True(DesktopProbe.SetCursorPos(80 + 60, 80 + 40));
        Frame(); // hovering first: the window now wants the mouse
        DesktopProbe.PostMessage(window.Handle, Native.WM_LBUTTONDOWN, 1, IntPtr.Zero);
        window.PumpMessages();
        Frame();
        DesktopProbe.PostMessage(window.Handle, Native.WM_LBUTTONUP, 0, IntPtr.Zero);
        window.PumpMessages();
        Frame();
        DesktopProbe.SetCursorPos(saved.X, saved.Y);

        Assert.Equal(1, clicks);
        ImGui.DestroyContext(context);
    }

    [Fact]
    public void Text_typed_into_a_real_window_reaches_the_field()
    {
        TestCategories.RequireDesktop();
        var context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(400, 200);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();

        using var window = new OverlayWindow("laniakea-text");
        window.Place(new Rect(80, 80, 400, 200));
        var input = new InputHandler(window.Handle);
        window.Input = input;

        var text = "";
        var field = Vector2.Zero;
        void Frame()
        {
            window.SetClickable(input.Update());
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(new Vector2(400, 200));
            ImGui.Begin("text", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);
            ImGui.InputText("##field", ref text, 64);
            field = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * 0.5f;
            ImGui.End();
            ImGui.Render();
        }

        DesktopProbe.GetCursorPos(out var saved);
        Frame();
        DesktopProbe.SetCursorPos(80 + (int)field.X, 80 + (int)field.Y);
        Frame();
        io.AddMouseButtonEvent(0, true);
        Frame();
        io.AddMouseButtonEvent(0, false);
        Frame();
        DesktopProbe.PostMessage(window.Handle, Native.WM_SETFOCUS, IntPtr.Zero, IntPtr.Zero);
        DesktopProbe.PostMessage(window.Handle, Native.WM_CHAR, (nint)'A', IntPtr.Zero);
        window.PumpMessages();
        Frame();
        Frame();
        DesktopProbe.SetCursorPos(saved.X, saved.Y);

        Assert.Equal("A", text);
        ImGui.DestroyContext(context);
    }

    [Fact]
    public void The_overlay_follows_its_target_and_hides_while_it_is_minimized()
    {
        TestCategories.RequireDesktop();
        using var target = new OverlayWindow("laniakea-target");
        target.Place(new Rect(300, 200, 800, 450));
        var area = new Rect(300, 200, 800, 450);

        var title = Title("follow");
        var options = new LaniakeaOptions
        {
            Title = title,
            AutoSave = false,
            ConfigsPage = false,
            ThemePage = false,
            StartHidden = true,
            MenuKey = Key.F8,
            PanicKey = Key.F9,
            TargetProcessId = Environment.ProcessId,
            TargetWindowClass = target.ClassName,
        };
        using var app = LaniakeaMenu.Create(new Sample(), options);
        try
        {
            app.Start();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        var overlay = WaitForOverlay(title);
        Assert.NotEqual(IntPtr.Zero, overlay);
        Assert.True(DesktopProbe.WaitFor(() => DesktopProbe.RectOf(overlay) == area),
            $"The overlay is at {DesktopProbe.RectOf(overlay)}, not {area}.");

        DesktopProbe.ShowWindow(target.Handle, 6); // SW_MINIMIZE
        Assert.True(DesktopProbe.WaitFor(() => !DesktopProbe.IsWindowVisible(overlay), 4000),
            "The overlay stayed visible over a minimized target.");

        DesktopProbe.ShowWindow(target.Handle, 9); // SW_RESTORE
        Assert.True(DesktopProbe.WaitFor(() => DesktopProbe.IsWindowVisible(overlay)
            && DesktopProbe.RectOf(overlay) == area, 4000),
            "The overlay didn't come back over the restored target.");
        Stop(app);
    }

    [Fact]
    public void The_panic_key_closes_the_overlay_and_writes_the_last_settings()
    {
        TestCategories.RequireDesktop();
        var title = Title("panic");
        var settings = new Sample();
        var options = new LaniakeaOptions
        {
            Title = title,
            ConfigsPage = false,
            ThemePage = false,
            StartHidden = true,
            MenuKey = Key.F8,
            PanicKey = Key.F24,
            AutoSave = true, SettingsFile = Path.Combine(Path.GetTempPath(), $"laniakea-panic-{Guid.NewGuid():N}.json"),
        };
        using var app = LaniakeaMenu.Create(settings, options);
        try
        {
            app.Start();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        Assert.NotEqual(IntPtr.Zero, WaitForOverlay(title));
        app.Set(s => s.On = true);
        Thread.Sleep(100);
        DesktopProbe.keybd_event(0x87, 0, 0, UIntPtr.Zero); // VK_F24 down
        Thread.Sleep(200); // let the overlay's 60 Hz key poll see it held
        DesktopProbe.keybd_event(0x87, 0, 2, UIntPtr.Zero); // up
        Assert.True(WaitForClosed(app.Closed), "The panic key didn't close the overlay.");
        Assert.Null(app.Error);
        Assert.Contains("\"On\": true", File.ReadAllText(options.SettingsFile!));
        File.Delete(options.SettingsFile!);
    }

    [Fact]
    public void Unload_closes_and_saves_like_the_menu_button()
    {
        TestCategories.RequireDesktop();
        var title = Title("unload");
        var options = new LaniakeaOptions
        {
            Title = title,
            ConfigsPage = false,
            ThemePage = false,
            StartHidden = true,
            MenuKey = Key.F8,
            PanicKey = Key.F9,
            AutoSave = true, SettingsFile = Path.Combine(Path.GetTempPath(), $"laniakea-unload-{Guid.NewGuid():N}.json"),
        };
        using var app = LaniakeaMenu.Create(new Sample(), options);
        try
        {
            app.Start();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Assert.Skip($"The overlay couldn't start here: {error.Message}");
            return;
        }

        Assert.NotEqual(IntPtr.Zero, WaitForOverlay(title));
        app.Set(s => s.On = true);
        Stop(app);
        Assert.Null(app.Error);
        Assert.Contains("\"On\": true", File.ReadAllText(options.SettingsFile!));
        File.Delete(options.SettingsFile!);
    }
}
