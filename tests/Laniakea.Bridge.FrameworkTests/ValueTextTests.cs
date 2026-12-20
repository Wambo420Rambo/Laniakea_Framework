using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace Laniakea.Bridge.FrameworkTests;

/// <summary>The game's value text on .NET Framework, where a number's default format drops digits.</summary>
public sealed class ValueTextTests
{
    [Fact]
    public void Floats_and_doubles_keep_every_digit()
    {
        const float single = 1.0000001f; // "G" writes "1"
        const double precise = 0.1 + 0.2; // "G" writes "0.3"
        Assert.Equal(single, float.Parse(Values.Format(single), CultureInfo.InvariantCulture));
        Assert.Equal(precise, double.Parse(Values.Format(precise), CultureInfo.InvariantCulture));
        Assert.Equal("[" + Values.Format(single) + "]", Values.Format(new List<float> { single })); // a list writes them alike
    }
}
