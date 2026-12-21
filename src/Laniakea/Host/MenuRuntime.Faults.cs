namespace Laniakea.Host;

// The developer's code runs inside guards: an error is reported (Faults) and the frame goes on.
internal sealed partial class MenuRuntime
{
    /// <summary>How long one frame may spend on queued work before the rest waits for the next frame.</summary>
    internal static readonly long PostedBudgetTicks = System.Diagnostics.Stopwatch.Frequency * 4 / 1000; // 4 ms

    // menu.Set changes, Visible, ShowPage, bridge messages: each runs alone, so one that throws doesn't drop the rest.
    // Work queued by work (a connect that follows the game's window) still runs this frame, but only
    // for PostedBudgetTicks: a flood from another thread or the game, or work that keeps queueing
    // more, waits for the next frame instead of freezing this one (shutdown still drains everything,
    // AppLifecycle.Drain). The first item always runs, so the queue always moves.
    private void RunPosted()
    {
        var until = System.Diagnostics.Stopwatch.GetTimestamp() + PostedBudgetTicks;
        var first = true;
        while (!_shutdown && (first || System.Diagnostics.Stopwatch.GetTimestamp() <= until) && _posted.TryDequeue(out var action))
        {
            first = false;
            try
            {
                action();
            }
            catch (Exception error)
            {
                Faults.Report("A change from your code", error);
            }
        }
    }

    /// <summary>
    /// The queued work alone, for a loop that can't start a frame (its device is being
    /// rebuilt). The bridge handshake is queued work: without this it would time out.
    /// </summary>
    internal void RunQueuedWork()
    {
        if (_shutdown || Error is not null) return;
        Context.MakeCurrent();
        RunPosted();
    }

    private static void Guard(Action? handler, string where)
    {
        if (handler is null) return;
        try
        {
            handler();
        }
        catch (Exception error)
        {
            Faults.Report(where, error);
        }
    }

    private void DrawUser(DrawContext draw)
    {
        if (_options.OnDraw is not { } onDraw) return;
        var clips = draw.Painter.ClipDepth;
        try
        {
            onDraw(draw);
        }
        catch (Exception error)
        {
            draw.Painter.PopClipsTo(clips); // a clip opened before the error would cut the menu's drawing
            Faults.Report("OnDraw", error);
        }
    }

    private void GuardVisibility(bool visible)
    {
        try
        {
            VisibilityChanged?.Invoke(visible);
        }
        catch (Exception error)
        {
            Faults.Report(visible ? "Shown handler" : "Hidden handler", error);
        }
    }
}
