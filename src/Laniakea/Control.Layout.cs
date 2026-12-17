namespace Laniakea;

public abstract partial class Control
{
    // Layout code runs before a control's guarded Draw. Keep a broken
    // override from shutting down the menu or throwing again every frame.
    private bool _heightFailed, _wideFailed, _fillsCardFailed;

    internal float LayoutHeight(Theme theme, string label)
    {
        if (!_heightFailed)
        {
            try
            {
                var height = Height(theme);
                if (float.IsFinite(height) && height >= 0f) return height;
                throw new InvalidOperationException("A control height must be finite and nonnegative.");
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                _heightFailed = true;
                Host.Faults.Report($"Row \"{label}\" height", error);
            }
        }
        return theme.RowHeight;
    }

    internal bool LayoutWide(string label)
    {
        if (_wideFailed) return false;
        try { return Wide; }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _wideFailed = true;
            Host.Faults.Report($"Row \"{label}\" width", error);
            return false;
        }
    }

    internal bool LayoutFillsCard(string label)
    {
        if (_fillsCardFailed) return false;
        try { return FillsCard; }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _fillsCardFailed = true;
            Host.Faults.Report($"Row \"{label}\" card layout", error);
            return false;
        }
    }
}
