using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Overlay;

namespace Laniakea.Tests;

public class KeyboardNavigationTests
{
    private sealed class Settings
    {
        [Toggle] public bool Enabled;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Overlay_flags_and_menu_policy_follow_the_explicit_option(bool optIn)
    {
        var options = optIn ? new LaniakeaOptions { KeyboardNavigation = true } : new LaniakeaOptions();
        Assert.Equal(optIn, options.KeyboardNavigation);
        var setup = MenuSetup.Build(new Settings(), options);
        Assert.Equal(optIn, setup.Context.KeyboardNavigation);

        // A preexisting keyboard flag must not silently opt this app in.
        var flags = LaniakeaOverlay.NavigationFlags(
            ImGuiConfigFlags.NavEnableKeyboard | ImGuiConfigFlags.NoMouseCursorChange, options.KeyboardNavigation);
        Assert.Equal(optIn, (flags & ImGuiConfigFlags.NavEnableKeyboard) != 0);
        Assert.True((flags & ImGuiConfigFlags.NavEnableGamepad) != 0);
        Assert.True((flags & ImGuiConfigFlags.NoMouseCursorChange) != 0);
        Assert.Equal(optIn, InputHandler.ForwardKey(ImGuiKey.Tab, options.KeyboardNavigation));
        Assert.True(InputHandler.ForwardKey(ImGuiKey.UpArrow, options.KeyboardNavigation));
        Assert.True(InputHandler.ForwardKey(ImGuiKey.K, options.KeyboardNavigation));
        Assert.True(InputHandler.ForwardKey(ImGuiKey.Backspace, options.KeyboardNavigation));
    }
    [Fact]
    public void Live_navigation_is_requested_immediately_but_captured_at_frame_boundary()
    {
        using var app = LaniakeaMenu.Create(new Settings());
        var context = app.Setup.Context;
        Assert.False(app.KeyboardNavigation);
        Assert.False(context.KeyboardNavigation);

        var enable = new Thread(() => app.KeyboardNavigation = true) { IsBackground = true };
        enable.Start();
        Assert.True(enable.Join(TimeSpan.FromSeconds(5)));
        Assert.True(app.KeyboardNavigation);
        Assert.False(context.KeyboardNavigation);
        Assert.True(context.CaptureKeyboardNavigation());

        app.KeyboardNavigation = false;
        Assert.False(app.KeyboardNavigation);
        Assert.True(context.KeyboardNavigation);
        Assert.False(context.CaptureKeyboardNavigation());
    }

}
