namespace Laniakea;

/// <summary>
/// A dropdown on a string member whose items come from code, read again each
/// time it opens. The saved value is the item's text. Made by
/// <c>[Dropdown(ItemsFrom = nameof(Profiles))]</c>.
/// </summary>
/// <param name="items">Called when the dropdown opens (and once at the start).</param>
internal sealed class TextDropdownControl(Func<IEnumerable<string>> items) : Control<string>
{
    private readonly List<string> _items = [];
    private bool _read;
    private bool _wasOpen;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref string value)
    {
        var open = context.PopupOpen;
        if (!_read || (open && !_wasOpen)) Read(value);
        _wasOpen = open;

        var index = _items.IndexOf(value ?? "");
        if (index < 0 && !string.IsNullOrEmpty(value))
        {
            _items.Insert(0, value); // a saved item that is gone from the list still shows
            index = 0;
        }

        DropdownView.Draw(context, _items, ref index);
        if (index >= 0 && index < _items.Count) value = _items[index];

        // Opened by this frame's click: read the items now, not a frame later, and put the
        // highlight on the selected item in the new list, so Enter picks what is shown.
        if (!open && context.PopupOpen)
        {
            Read(value);
            _wasOpen = true;
            context.PopupInput.PopupIndex = Math.Max(0, _items.IndexOf(value ?? ""));
        }
    }

    private void Read(string? current)
    {
        _read = true;
        _items.Clear();
        try
        {
            foreach (var item in items())
                if (item is not null && !_items.Contains(item)) _items.Add(item);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // The developer's list failed: show what is selected, nothing else.
        }

        if (!string.IsNullOrEmpty(current) && !_items.Contains(current)) _items.Insert(0, current);
    }
}
