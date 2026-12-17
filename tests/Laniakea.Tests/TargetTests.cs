using System.Numerics;
using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>A pretend Windows: one game window that can move, minimize, close and lose focus.</summary>
internal sealed class FakeWindows : IWindowSource
{
    public string? Running = "Bloodshed";
    public IntPtr Game = new(42);
    public Rect Area = new(100, 50, 1280, 720);
    public bool Minimized;
    public IntPtr Front;
    public readonly List<IntPtr> Activated = [];
    public int Finds;
    public string? WindowClass;
    public readonly IntPtr Own = new(7); // a window of this process (the overlay)

    public IntPtr Find(string? name, int processId, string? windowClass, bool showingOnly = false)
    {
        Finds++;
        WindowClass = windowClass;
        return Running is not null && (name == Running || processId == 1234) ? Game : IntPtr.Zero;
    }

    public bool TryGetClientArea(IntPtr window, out Rect area, out WindowVisibility visibility)
    {
        var alive = Running is not null && window == Game;
        visibility = Minimized ? WindowVisibility.Minimized : WindowVisibility.Visible;
        area = alive && !Minimized ? Area : default;
        return alive;
    }

    public IntPtr Foreground() => Front;
    public int ProcessOf(IntPtr window) => window == Own ? Environment.ProcessId : 99;
    public void Activate(IntPtr window) => Activated.Add(window);
}

public class TargetOptionTests
{
    [Theory]
    [InlineData("Bloodshed.exe", "Bloodshed")]
    [InlineData("Bloodshed", "Bloodshed")]
    [InlineData(" Bloodshed.EXE ", "Bloodshed")]
    [InlineData(@"C:\Games\Bloodshed\Bloodshed.exe", "Bloodshed")]
    [InlineData("My.Game", "My.Game")]
    public void The_target_name_works_with_or_without_exe(string target, string name) =>
        Assert.Equal(name, new LaniakeaOptions { Target = target }.TargetName);

    [Fact]
    public void No_target_means_no_tracking()
    {
        Assert.False(new LaniakeaOptions().HasTarget);
        Assert.True(new LaniakeaOptions { Target = "x.exe" }.HasTarget);
        Assert.True(new LaniakeaOptions { TargetProcessId = 5 }.HasTarget);
        Assert.True(new LaniakeaOptions { TargetWindow = 9 }.HasTarget);
    }

    [Fact]
    public void A_bad_target_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { Target = ".exe" }.Validate());
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { Target = "  " }.Validate());
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { TargetProcessId = -1 }.Validate());
    }
}

public class TargetTrackerTests
{
    private readonly FakeWindows _windows = new();
    private int _found, _lost;

    private TargetTracker Tracker(LaniakeaOptions? options = null)
    {
        var tracker = new TargetTracker(options ?? new LaniakeaOptions { Target = "Bloodshed.exe" }, _windows);
        tracker.Appeared += () => _found++;
        tracker.Lost += () => _lost++;
        return tracker;
    }

    [Fact]
    public void The_game_is_found_and_followed()
    {
        var tracker = Tracker();
        tracker.Update(0);
        Assert.True(tracker.Showing);
        Assert.Equal(new Rect(100, 50, 1280, 720), tracker.Area);
        Assert.Equal(1, _found);

        // Observe multiple positions within the 250 ms missing-window lookup interval.
        _windows.Area = new Rect(116, 65, 1280, 720);
        tracker.Update(16);
        Assert.Equal(new Rect(116, 65, 1280, 720), tracker.Area);
        _windows.Area = new Rect(132, 80, 1280, 720);
        tracker.Update(32);
        Assert.Equal(new Rect(132, 80, 1280, 720), tracker.Area);
        Assert.Equal(1, _found);
        Assert.Equal(1, _windows.Finds);
    }

    [Fact]
    public void The_window_class_option_is_passed_to_the_lookup()
    {
        Tracker(new LaniakeaOptions { Target = "Bloodshed.exe", TargetWindowClass = " UnityWndClass " }).Update(0);
        Assert.Equal("UnityWndClass", _windows.WindowClass);
        Tracker().Update(0);
        Assert.Null(_windows.WindowClass);
    }

    [Fact]
    public void A_game_that_isnt_running_yet_is_found_when_it_starts()
    {
        _windows.Running = null;
        var tracker = Tracker();
        tracker.Update(0);
        Assert.False(tracker.Found);
        Assert.False(tracker.Showing);
        _windows.Running = "Bloodshed";
        tracker.Update(16);
        Assert.False(tracker.Found);
        Assert.Equal(1, _windows.Finds); // no enumeration every frame while missing
        tracker.Update(250);
        Assert.True(tracker.Showing);
        Assert.Equal((1, 0), (_found, _lost));
    }

    [Fact]
    public void Minimized_shows_nothing_but_isnt_lost()
    {
        var tracker = Tracker();
        tracker.Update(0);
        _windows.Minimized = true;
        tracker.Update(250);
        Assert.True(tracker.Found);
        Assert.False(tracker.Showing);
        _windows.Minimized = false;
        tracker.Update(500);
        Assert.True(tracker.Showing);
        Assert.Equal((1, 0), (_found, _lost));
    }

    [Fact]
    public void Closing_the_game_raises_lost_and_a_restart_raises_found()
    {
        var tracker = Tracker();
        tracker.Update(0);
        _windows.Running = null;
        tracker.Update(250);
        Assert.False(tracker.Found);
        Assert.Equal(default, tracker.Area);
        Assert.Equal((1, 1), (_found, _lost));
        _windows.Running = "Bloodshed";
        tracker.Update(500);
        Assert.Equal((2, 1), (_found, _lost));
    }

    [Fact]
    public void A_recreated_window_is_picked_up_quietly()
    {
        var tracker = Tracker();
        tracker.Update(0);
        _windows.Game = new IntPtr(43); // new resolution: the game made a new window
        tracker.Update(250);
        Assert.Equal(new IntPtr(43), tracker.Window);
        Assert.Equal((1, 0), (_found, _lost));
    }

    [Fact]
    public void While_found_the_game_isnt_searched_for_again()
    {
        var tracker = Tracker();
        for (var now = 0; now < 5000; now += 250) tracker.Update(now);
        Assert.Equal(1, _windows.Finds);
    }

    [Fact]
    public void By_process_id_or_window_handle()
    {
        var byId = Tracker(new LaniakeaOptions { TargetProcessId = 1234 });
        byId.Update(0);
        Assert.True(byId.Showing);

        var byWindow = Tracker(new LaniakeaOptions { TargetWindow = 42 });
        byWindow.Update(0);
        Assert.True(byWindow.Showing);
        Assert.Equal(0, _windows.Finds - 1); // the handle needs no search
    }

    [Fact]
    public void Keys_count_only_while_the_game_or_laniakea_is_in_front()
    {
        var tracker = Tracker();
        _windows.Front = _windows.Game;
        tracker.Update(0);
        Assert.True(tracker.KeysAllowed);

        _windows.Front = _windows.Own;
        tracker.Update(1);
        Assert.True(tracker.KeysAllowed);

        _windows.Front = new IntPtr(500); // a browser
        tracker.Update(2);
        Assert.False(tracker.KeysAllowed);

        _windows.Front = IntPtr.Zero;
        tracker.Update(3);
        Assert.False(tracker.KeysAllowed);
    }

    [Fact]
    public void A_bridged_games_process_without_a_window_acts_like_no_target()
    {
        _windows.Running = null; // a console game, or the window isn't up yet
        var tracker = new TargetTracker(new LaniakeaOptions(), _windows, processId: 1234);
        _windows.Front = new IntPtr(500);
        tracker.Update(0);
        Assert.True(tracker.Standby);
        Assert.True(tracker.KeysAllowed);

        _windows.Running = "Bloodshed";
        tracker.Update(250);
        Assert.False(tracker.Standby);
        Assert.True(tracker.Showing);
        _windows.Running = null;
        tracker.Update(500);
        Assert.False(tracker.Standby); // found once: from now on it is the game
        Assert.False(tracker.KeysAllowed);
    }

    [Fact]
    public void A_named_target_is_required()
    {
        var tracker = Tracker();
        Assert.True(tracker.Required);
        Assert.False(tracker.Standby);
    }

    [Fact]
    public void Keys_can_be_allowed_everywhere()
    {
        var tracker = Tracker(new LaniakeaOptions { Target = "Bloodshed", KeysOnlyWhenTargetFocused = false });
        _windows.Front = new IntPtr(500);
        tracker.Update(0);
        Assert.True(tracker.KeysAllowed);
    }

    [Fact]
    public void Focus_goes_back_to_the_game_only_from_laniakea()
    {
        var tracker = Tracker();
        tracker.Update(0);
        _windows.Front = new IntPtr(500); // the user alt-tabbed away: leave it
        tracker.ReturnFocus();
        Assert.Empty(_windows.Activated);

        _windows.Front = _windows.Own;
        tracker.ReturnFocus();
        Assert.Equal([_windows.Game], _windows.Activated);
    }
}

public class OverlayStyleTests
{
    private const int Topmost = 0x8, Transparent = 0x20, Layered = 0x80000, NoActivate = 0x08000000;

    [Fact]
    public void While_click_through_the_overlay_never_takes_the_keyboard()
    {
        var style = Overlay.OverlayWindow.StyleFor(Topmost, clickable: false);
        Assert.Equal(Topmost | Transparent | Layered | NoActivate, style);
    }

    [Fact]
    public void While_the_menu_wants_the_mouse_the_overlay_can_activate_so_typing_works()
    {
        // A WS_EX_NOACTIVATE window never gets WM_CHAR: the search box would stay empty.
        var style = Overlay.OverlayWindow.StyleFor(Topmost, clickable: true);
        Assert.Equal(0, style & NoActivate);
        Assert.Equal(0, style & Transparent);
    }
}
