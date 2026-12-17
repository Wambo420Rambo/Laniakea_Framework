using System.Linq;
using Laniakea.Tests.Shared;
using Xunit;

namespace Laniakea.Bridge.FrameworkTests;

/// <summary>The game side's end of the wire on .NET Framework, against the cases the menu's tests read too.</summary>
public sealed class WireConformanceTests
{
    [Fact]
    public void Every_shared_case_splits_and_joins_like_on_the_menu()
    {
        var cases = WireVectors.Load();
        Assert.True(cases.Count >= 10);
        foreach (var item in cases)
        {
            Assert.True(item.Fields.SequenceEqual(Wire.Split(item.Wire)), "split: " + item.Name);
            if (!item.SplitOnly) Assert.True(item.Wire == Wire.Line(item.Fields.ToArray()), "join: " + item.Name);
        }
    }
}
