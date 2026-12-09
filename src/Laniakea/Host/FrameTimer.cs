using System.Diagnostics;

namespace Laniakea.Host;

/// <summary>
/// How long each frame's work takes, split into Laniakea UI's own part and the
/// developer's <c>OnDraw</c>, averaged over half a second so the watermark
/// can show it without flickering. Costs two timestamps a frame.
/// </summary>
internal sealed class FrameTimer
{
    private static readonly long Window = Stopwatch.Frequency / 2;
    private long _frameStart, _drawStart, _drawTicks;
    private long _windowStart = Stopwatch.GetTimestamp();
    private long _sumLaniakea, _sumDraw;
    private int _frames;

    /// <summary>Average Laniakea UI time per frame, in hundredths of a millisecond (12 = 0.12 ms).</summary>
    public int Laniakea { get; private set; }

    /// <summary>Average OnDraw time per frame, in hundredths of a millisecond.</summary>
    public int Draw { get; private set; }

    public void BeginFrame()
    {
        _frameStart = Stopwatch.GetTimestamp();
        _drawTicks = 0;
    }

    public void BeginDraw() => _drawStart = Stopwatch.GetTimestamp();

    public void EndDraw() => _drawTicks += Stopwatch.GetTimestamp() - _drawStart;

    public void EndFrame()
    {
        var now = Stopwatch.GetTimestamp();
        _sumLaniakea += now - _frameStart - _drawTicks;
        _sumDraw += _drawTicks;
        _frames++;
        if (now - _windowStart < Window) return;

        Laniakea = Hundredths(_sumLaniakea / _frames);
        Draw = Hundredths(_sumDraw / _frames);
        (_sumLaniakea, _sumDraw, _frames, _windowStart) = (0, 0, 0, now);
    }

    private static int Hundredths(long ticks) => (int)Math.Min(int.MaxValue, ticks * 100_000 / Stopwatch.Frequency);
}
