namespace Laniakea.Overlay;

internal enum TextureSelection { Skip, Unchanged, Bind }

internal static class TextureBinding
{
    internal static TextureSelection Select<T>(Dictionary<IntPtr, T> textures, IntPtr requested, IntPtr bound, out T? texture)
        where T : class
    {
        texture = null;
        if (requested == IntPtr.Zero) return TextureSelection.Skip;
        if (requested == bound) return TextureSelection.Unchanged;
        return textures.TryGetValue(requested, out texture) ? TextureSelection.Bind : TextureSelection.Skip;
    }
}

// A lease exists only after a successful Map. Consecutive using declarations
// unwind the first map even if the second Map (or subsequent work) throws.
internal readonly ref struct GraphicsMap<TState, TData> : IDisposable
{
    private readonly TState _state;
    private readonly Action<TState> _unmap;
    public TData Data { get; }

    internal GraphicsMap(TState state, Func<TState, TData> map, Action<TState> unmap)
    {
        Data = map(state);
        _state = state;
        _unmap = unmap;
    }

    public void Dispose() => _unmap(_state);
}
