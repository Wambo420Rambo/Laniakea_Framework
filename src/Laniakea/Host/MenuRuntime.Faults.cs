namespace Laniakea.Host;

// The developer's code runs inside guards: an error is reported (Faults) and the frame goes on.
internal sealed partial class MenuRuntime
{
    // menu.Set changes, Visible, ShowPage, bridge messages: each runs alone, so one that throws doesn't drop the rest.
    private void RunPosted()
    {
        while (_posted.TryDequeue(out var action))
        {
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
