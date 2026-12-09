namespace Laniakea.Tests;

// The second file of a partial settings class: its members sit on lower line
// numbers than the first file's, so a line-only sort would put them first.
public sealed partial class PartialSettings
{
    [Toggle] public bool Boxes;
    [Toggle] public bool Names;
}
