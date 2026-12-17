namespace Laniakea.Overlay;

// The constructor transfers the completed device to the overlay on success.
internal sealed class DeviceConstruction : IDisposable
{
    private readonly List<IDisposable> _owned = [];

    internal T Own<T>(T resource) where T : IDisposable
    {
        _owned.Add(resource);
        return resource;
    }

    internal void Complete() => _owned.Clear();

    public void Dispose()
    {
        // This scope rolls back a failed constructor. Cleanup cannot replace
        // the acquisition exception or prevent releasing earlier resources.
        for (var i = _owned.Count - 1; i >= 0; i--)
        {
            try { _owned[i].Dispose(); }
            catch (Exception) { }
        }
        _owned.Clear();
    }
}