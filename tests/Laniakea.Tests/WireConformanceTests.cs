using Laniakea.Bridge;
using Laniakea.Tests.Shared;

namespace Laniakea.Tests;

/// <summary>
/// The menu's end of the wire against the shared cases in wire-vectors.txt; the
/// game side's tests on .NET Framework read the same file.
/// </summary>
public sealed class WireConformanceTests
{
    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var item in WireVectors.Load()) data.Add(item.Name);
        return data;
    }

    private static WireVectors.Case Find(string name) => WireVectors.Load().Single(item => item.Name == name);

    [Fact]
    public void The_shared_cases_are_there()
    {
        Assert.True(WireVectors.Load().Count >= 10);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_case_splits_into_its_fields(string name)
    {
        var item = Find(name);
        Assert.Equal(item.Fields, Wire.Split(item.Wire));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_case_joins_back_into_its_line(string name)
    {
        var item = Find(name);
        if (item.SplitOnly) return;
        Assert.Equal(item.Wire, Wire.Line(item.Fields.ToArray()));
    }
}
