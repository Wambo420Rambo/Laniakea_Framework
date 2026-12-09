namespace Laniakea.Rendering;

// Putting the clip stack back after the developer's drawing threw halfway.
public readonly partial struct Painter
{
    /// <summary>How many clips are open on this draw list.</summary>
    internal int ClipDepth => _list._ClipRectStack.Size;

    /// <summary>Closes clips until only <paramref name="depth"/> are open.</summary>
    internal void PopClipsTo(int depth)
    {
        while (_list._ClipRectStack.Size > depth) _list.PopClipRect();
    }
}
