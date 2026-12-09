namespace Laniakea.Tests;

/// <summary>
/// One collection for everything that touches ImGui, a window, the foreground
/// state, DXGI or the GPU. Tests in a collection never run in parallel, and
/// this collection is marked non-parallel, so an ImGui context or a focus test
/// can never race another one. Every drawing test uses this collection too:
/// ImGui's current context and fonts are process-wide.
/// </summary>
[CollectionDefinition(TestCategories.WindowsDesktopCollection, DisableParallelization = true)]
public sealed class WindowsDesktopCollection
{
}
