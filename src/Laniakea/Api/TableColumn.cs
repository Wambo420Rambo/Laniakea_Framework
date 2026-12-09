namespace Laniakea;

/// <summary>
/// One column of <see cref="Ui.Table{T}"/>: its title and the text each row
/// shows in it. Clicking the title sorts by <see cref="SortBy"/> (or the text).
/// <code>new TableColumn&lt;Player&gt;("Name", p => p.Name) { Width = 140 }</code>
/// </summary>
public sealed class TableColumn<T>(string title, Func<T, string> text)
{
    /// <summary>The column's title.</summary>
    public string Title { get; init; } = title;

    /// <summary>The text a row shows in this column.</summary>
    public Func<T, string> Text { get; init; } = text;

    /// <summary>Width in pixels; 0 shares the space left with the other 0-width columns.</summary>
    public float Width { get; init; }

    /// <summary>What the column sorts by (a number sorts as a number). Default: its text.</summary>
    public Func<T, IComparable?>? SortBy { get; init; }

    /// <summary>Text lines up on the right (numbers).</summary>
    public bool AlignRight { get; init; }
}
