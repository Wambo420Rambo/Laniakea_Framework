using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Laniakea.Bridge;
using Laniakea.Tests.Shared;
using Xunit;

namespace Laniakea.Bridge.FrameworkTests;

/// <summary>
/// LaniakeaLink on .NET Framework 4.8 (the runtime nearest Unity's Mono):
/// connecting, values, presses, callbacks only in Poll, losing the menu, and
/// a Dispose that ends the link's threads.
/// </summary>
public sealed class LinkOnFrameworkTests
{
    private static string NewName() => "fx-" + Guid.NewGuid().ToString("N").Substring(0, 12);

    private static void Until(Func<bool> condition, LaniakeaLink? link = null)
    {
        var deadline = Environment.TickCount + 10_000;
        while (!condition())
        {
            link?.Poll();
            Assert.True(Environment.TickCount < deadline, "Timed out.");
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void A_link_connects_reads_settings_and_runs_callbacks_only_in_Poll()
    {
        var name = NewName();
        using var menu = new FakeMenu(name, ("Fov", "90"), ("Immortal", "true"));
        using var link = LaniakeaLink.Connect(name);
        var connected = 0;
        var callbackThreads = new List<int>();
        link.MenuConnected += () =>
        {
            connected++;
            callbackThreads.Add(Thread.CurrentThread.ManagedThreadId);
        };

        Until(() => link.Connected);
        Assert.Equal(0, connected); // nothing runs on the pipe thread
        link.Poll();

        Assert.Equal(1, connected);
        Assert.All(callbackThreads, id => Assert.Equal(Thread.CurrentThread.ManagedThreadId, id));
        Assert.Equal(90f, link.Get("Fov", 0f));
        Assert.True(link.Get("Immortal", false));
    }

    [Fact]
    public void A_setting_that_changes_many_times_between_polls_is_reported_once_with_its_newest_value()
    {
        var name = NewName();
        using var menu = new FakeMenu(name, ("Fov", "90"));
        using var link = LaniakeaLink.Connect(name);
        var changes = new List<string>();
        link.Changed += (setting, value) => changes.Add(setting + "=" + value);
        Until(() => link.Connected, link);

        for (var i = 0; i < 500; i++) menu.Send(Wire.Set, "Fov", i.ToString());
        Until(() => Math.Abs(link.Get("Fov", -1f) - 499f) < 0.001f);
        link.Poll();

        Assert.Equal("Fov=499", changes.Last());
        Assert.True(changes.Count < 50, $"{changes.Count} Changed callbacks for one setting");
    }

    [Fact]
    public void Publish_and_button_presses_cross_the_pipe()
    {
        var name = NewName();
        using var menu = new FakeMenu(name);
        using var link = LaniakeaLink.Connect(name);
        var presses = 0;
        using var _ = link.On("Heal", () => presses++);
        Until(() => link.Connected, link);

        link.Publish("Health", 42);
        Assert.True(menu.Heard.TryTake(out var heard, 5000, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { Wire.Publish, "Health", "42" }, heard!.ToArray());

        menu.Send(Wire.Press, "Heal");
        Until(() => presses == 1, link);
    }

    [Fact]
    public void Losing_the_menu_turns_everything_back_to_its_fallback_and_says_so_once()
    {
        var name = NewName();
        var menu = new FakeMenu(name, ("Fov", "120"));
        using var link = LaniakeaLink.Connect(name);
        var lost = 0;
        link.MenuLost += () => lost++;
        Until(() => link.Connected, link);

        menu.Dispose();
        Until(() => !link.Connected);
        link.Poll();

        Assert.Equal(1, lost);
        Assert.Equal(7f, link.Get("Fov", 7f));
    }

    // On .NET Framework a pipe's ReadAsync ignores its token once started: the timeout has to
    // end the wait itself. FakeMenu answers with protocol 4 and never sends beat.
    [Fact]
    public void A_silent_protocol_4_menu_is_dropped_on_the_old_runtime_too()
    {
        var name = NewName();
        using var menu = new FakeMenu(name, ("Fov", "90"));
        using var link = LaniakeaLink.Connect(name);
        // The internal test seam, set before the menu's ready can arrive.
        typeof(LaniakeaLink).GetField("MenuTimeout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(link, TimeSpan.FromMilliseconds(400));
        Until(() => link.Connected);

        var watch = Stopwatch.StartNew();
        Until(() => !link.Connected);
        Assert.True(watch.ElapsedMilliseconds < 5000, $"The silent menu was dropped after {watch.ElapsedMilliseconds} ms");
    }

    // F6 on the old runtime: closing the handle has to end the blocked read here too,
    // and Dispose waits for it, so a hot-reloading plugin leaves no threads behind.
    [Fact]
    public void Fifty_connect_and_dispose_cycles_leave_no_threads_behind()
    {
        void Cycle()
        {
            var name = NewName();
            using var menu = new FakeMenu(name, ("Fov", "90"));
            var link = LaniakeaLink.Connect(name);
            Until(() => link.Connected);
            link.Dispose();
            link.Dispose();
        }

        for (var i = 0; i < 3; i++) Cycle();
        var before = Threads();
        for (var i = 0; i < 50; i++) Cycle();
        var after = Threads();

        Assert.True(after - before < 5, $"50 cycles left {after - before} threads behind ({before} → {after}).");
    }

    [Fact]
    public void Disposing_a_link_that_never_found_a_menu_returns_promptly()
    {
        var link = LaniakeaLink.Connect(NewName());
        Thread.Sleep(200); // waiting for a menu now
        var watch = Stopwatch.StartNew();
        link.Dispose();
        Assert.True(watch.ElapsedMilliseconds < 2500, $"Dispose took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void A_setting_handle_keeps_exact_collection_ids_without_sharing_mutable_values()
    {
        var name = NewName();
        using var menu = new FakeMenu(name, ("Ids", "[9007199254740993,18446744073709551615]"));
        using var link = LaniakeaLink.Connect(name);
        Until(() => link.Connected, link);

        var ids = link.Setting<List<ulong>>("Ids");
        var expected = new[] { 9007199254740993UL, ulong.MaxValue };
        Assert.Equal(expected, ids.Value);
        ids.Value.Clear();
        Assert.Equal(expected, ids.Value);
    }

    private static int Threads()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Thread.Sleep(100);
        using var process = Process.GetCurrentProcess();
        return process.Threads.Count;
    }
}
