namespace Laniakea;

/// <summary>
/// Hands data from your own thread to <see cref="LaniakeaOptions.OnDraw"/> without
/// locks. Your thread builds a new object and publishes it; the draw reads the
/// latest one. Swapping one reference is atomic, so the draw never sees half
/// of an update.
/// <code>
/// var targets = new Shared&lt;List&lt;Target&gt;&gt;([]);
/// // your thread, each tick:
/// targets.Publish(FindTargets());           // a NEW list each time
/// // OnDraw:
/// foreach (var t in targets.Latest) painter.Circle(t.Screen, 4, colour);
/// </code>
/// </summary>
/// <remarks>
/// Don't change an object after publishing it: the draw may be reading it.
/// Build the next one instead. Use <see cref="Age"/> to hide data that has gone
/// stale (your thread stopped or fell behind).
/// </remarks>
public sealed class Shared<T>(T initial) where T : class
{
    private volatile Holder _current = new(initial, Environment.TickCount64);

    /// <summary>The last object published (or the initial one). Safe from any thread.</summary>
    public T Latest => _current.Value;

    /// <summary>Time since the last <see cref="Publish"/> (or since this was made).</summary>
    public TimeSpan Age => TimeSpan.FromMilliseconds(Environment.TickCount64 - _current.At);

    /// <summary>Makes <paramref name="value"/> the latest. Safe from any thread.</summary>
    public void Publish(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _current = new Holder(value, Environment.TickCount64);
    }

    // Value and time swap together.
    private sealed record Holder(T Value, long At);
}
