using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea.Tests;

public sealed class TargetHandoffTests
{
    private const int GameProcess = 1234;
    private const string GameName = "TestTarget";
    private const string GameClass = "GameWindow";

    [Theory]
    [InlineData("name")]
    [InlineData("pid")]
    [InlineData("bridge")]
    public void A_hidden_window_hands_off_only_to_a_visible_window_of_its_process(string scope)
    {
        var old = new Window(101);
        var source = new Windows(old);
        var options = new LaniakeaOptions
        {
            Target = scope == "name" ? GameName + ".exe" : null,
            TargetProcessId = scope == "pid" ? GameProcess : 0,
            TargetWindowClass = GameClass,
        };
        var tracker = new TargetTracker(options, source, scope == "bridge" ? GameProcess : 0);
        var (appeared, lost) = (0, 0);
        tracker.Appeared += () => appeared++;
        tracker.Lost += () => lost++;

        tracker.Update(0);
        Assert.True(tracker.Showing);
        Assert.Equal(old.Handle, tracker.Window);

        // Don't jump to another process or a splash. A larger minimized window
        // must not mask a smaller replacement that actually has a client area.
        old.Hidden = true;
        source.Open.Add(new Window(301, Process: 5678, Width: 2000));
        source.Open.Add(new Window(302, Class: "Splash", Width: 2000));
        source.Open.Add(new Window(303, Width: 2000) { Minimized = true });
        source.Open.Add(new Window(304, Width: 0));
        tracker.Update(250);
        Assert.True(tracker.Found);
        Assert.False(tracker.Showing);
        Assert.Equal(old.Handle, tracker.Window);

        var successor = new Window(202, Width: 1000);
        source.Open.Add(successor);
        source.Front = successor.Handle;
        tracker.Update(251);
        Assert.Equal(old.Handle, tracker.Window); // don't enumerate on every hidden frame

        tracker.Update(500);
        Assert.Equal(successor.Handle, tracker.Window);
        Assert.True(tracker.Showing);
        Assert.True(tracker.KeysAllowed);
        Assert.Equal(successor.Bounds, tracker.Area);
        Assert.Equal((1, 0), (appeared, lost)); // the game never left
        Assert.Equal(3, source.Lookups.Count);
        Assert.False(source.Lookups[0].ShowingOnly);
        Assert.All(source.Lookups.Skip(1), lookup => Assert.Equal((null, GameProcess, GameClass, true), lookup));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_minimized_target_waits_for_restore_without_hunting_for_other_windows(bool alsoHidden)
    {
        var old = new Window(101);
        var source = new Windows(old);
        var tracker = new TargetTracker(new LaniakeaOptions { TargetProcessId = GameProcess }, source);
        tracker.Update(0);

        old.Minimized = true;
        old.Hidden = alsoHidden;
        source.Open.Add(new Window(202));
        tracker.Update(500);
        Assert.Equal(old.Handle, tracker.Window);
        Assert.False(tracker.Showing);
        Assert.Single(source.Lookups);

        old.Minimized = false;
        old.Hidden = false;
        tracker.Update(501);
        Assert.True(tracker.Showing);
        Assert.Equal(old.Handle, tracker.Window);
    }

    [Fact]
    public void An_explicit_window_handle_never_hands_off_when_hidden()
    {
        var old = new Window(101);
        var source = new Windows(old);
        var tracker = new TargetTracker(new LaniakeaOptions { TargetWindow = old.Handle }, source);
        tracker.Update(0);
        old.Hidden = true;
        source.Open.Add(new Window(202));

        tracker.Update(500);
        Assert.Equal(old.Handle, tracker.Window);
        Assert.False(tracker.Showing);
        Assert.Empty(source.Lookups);

        old.Hidden = false;
        tracker.Update(501);
        Assert.True(tracker.Showing);
        Assert.Equal(old.Handle, tracker.Window);
    }

    // Audit B6: after the game closed, Windows gave its window handle to another program.
    [Fact]
    public void A_window_handle_reused_by_another_process_is_not_followed()
    {
        var old = new Window(101);
        var source = new Windows(old);
        var tracker = new TargetTracker(new LaniakeaOptions { TargetProcessId = GameProcess }, source);
        var lost = 0;
        tracker.Lost += () => lost++;
        tracker.Update(0);
        Assert.Equal(old.Handle, tracker.Window);

        source.Open[0] = new Window(101, Process: 9999); // same handle, another owner
        tracker.Update(1);
        Assert.Equal(old.Handle, tracker.Window); // the owner is checked on the lookup interval, not every frame
        tracker.Update(500);
        Assert.False(tracker.Found);
        Assert.Equal(1, lost);
    }

    private sealed record Window(nint Handle, int Process = GameProcess, string Class = GameClass, int Width = 1280)
    {
        public bool Hidden, Minimized;
        public Rect Bounds => new(100, 50, Width, 720);
    }

    private sealed class Windows(Window original) : IWindowSource
    {
        public readonly List<Window> Open = [original];
        public readonly List<(string? Name, int Process, string? Class, bool ShowingOnly)> Lookups = [];
        public nint Front = original.Handle;

        public nint Find(string? name, int processId, string? windowClass, bool showingOnly = false)
        {
            Lookups.Add((name, processId, windowClass, showingOnly));
            return Open.Where(window => !window.Hidden && (window.Process == processId || name == GameName) &&
                    (windowClass is null || window.Class == windowClass) &&
                    (!showingOnly || (!window.Minimized && window.Width > 0)))
                .OrderByDescending(window => window.Width).FirstOrDefault()?.Handle ?? 0;
        }

        public bool TryGetClientArea(nint window, out Rect area, out WindowVisibility visibility)
        {
            var match = Open.Find(candidate => candidate.Handle == window);
            visibility = match is { Minimized: true } ? WindowVisibility.Minimized :
                match is { Hidden: true } ? WindowVisibility.Hidden : WindowVisibility.Visible;
            area = visibility == WindowVisibility.Visible && match is not null ? match.Bounds : default;
            return match is not null;
        }

        public nint Foreground() => Front;
        public int ProcessOf(nint window) => Open.Find(candidate => candidate.Handle == window)?.Process ?? 0;
        public void Activate(nint window) => Front = window;
    }
}
