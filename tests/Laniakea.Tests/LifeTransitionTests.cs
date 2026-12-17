using Laniakea.Host;

namespace Laniakea.Tests;

/// <summary>Every move of the lifecycle's transition table, made through the calls that make it, and the moves it refuses.</summary>
[Collection(TestCategories.WindowsDesktopCollection)] // Begin claims the process's one menu
public sealed class LifeTransitionTests
{
    private static AppLifecycle Life() => new(new object(), "life-" + Guid.NewGuid().ToString("N"), singleInstance: false);

    private static readonly HashSet<(LifeState, LifeState)> Expected =
    [
        (LifeState.Created, LifeState.Running),
        (LifeState.Created, LifeState.RunningAttached),
        (LifeState.Running, LifeState.Created),
        (LifeState.RunningAttached, LifeState.Created),
        (LifeState.Created, LifeState.Closed),
        (LifeState.Running, LifeState.Closed),
        (LifeState.RunningAttached, LifeState.Closed),
        (LifeState.Closed, LifeState.Closed),
    ];

    [Fact]
    public void The_table_allows_exactly_the_listed_moves_out_of_all_sixteen()
    {
        var states = Enum.GetValues<LifeState>();
        Assert.Equal(4, states.Length);
        foreach (var from in states)
            foreach (var to in states)
                Assert.True(Expected.Contains((from, to)) == LifeTransitions.IsAllowed(from, to), $"{from} → {to}");
        Assert.Equal(Expected.Count, LifeTransitions.Allowed.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_start_that_fails_goes_back_to_created_and_can_start_again(bool attached)
    {
        var life = Life();
        life.Begin(attached);
        Assert.Equal(attached ? LifeState.RunningAttached : LifeState.Running, life.State);
        life.Abandon();
        Assert.Equal(LifeState.Created, life.State);
        life.Begin(attached);
        life.Close();
        Assert.Equal(LifeState.Closed, life.State);
    }

    [Fact]
    public void An_app_closed_before_it_started_may_be_closed_again()
    {
        var life = Life();
        Assert.True(life.TryCloseBeforeStart());
        Assert.Equal(LifeState.Closed, life.State);
        life.Close(); // Dispose does this after TryCloseBeforeStart
        Assert.Equal(LifeState.Closed, life.State);
        Assert.True(life.Completion.IsCompleted);
    }

    [Fact]
    public void A_closed_app_never_comes_back()
    {
        var life = Life();
        life.Begin();
        life.Close();
        Assert.Throws<InvalidOperationException>(() => life.Begin());
        Assert.Throws<InvalidOperationException>(() => life.Abandon());
        Assert.False(life.TryCloseBeforeStart());
        Assert.Equal(LifeState.Closed, life.State);
    }

    [Fact]
    public void An_app_that_never_started_is_not_closed_as_if_it_ran()
    {
        var life = Life();
        var error = Assert.Throws<InvalidOperationException>(() => life.Close());
        Assert.Contains("Created", error.Message);
        Assert.Equal(LifeState.Created, life.State);
        Assert.False(life.Completion.IsCompleted);
    }
}
