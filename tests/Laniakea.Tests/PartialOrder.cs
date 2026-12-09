using Laniakea.Model;

namespace Laniakea.Tests;

/// <summary>A partial settings class keeps each file's rows together, files by name.</summary>
public sealed partial class PartialSettings
{
    // Padding so these members are on higher lines than the other file's.
    //
    //
    //
    //
    [Page("Main")]
    [Toggle] public bool Aim;
    [Toggle] public bool Smooth;
}

public sealed class PartialOrderTests
{
    [Fact]
    public void Each_file_keeps_its_rows_together_and_files_come_by_name()
    {
        var names = MenuModel.Build(new PartialSettings()).AllRows.Select(r => r.Member!.Name).ToList();
        Assert.Equal(["Aim", "Smooth", "Boxes", "Names"], names);
    }
}
