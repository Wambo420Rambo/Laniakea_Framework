using System.Numerics;

namespace Laniakea.Tests;

public class ColorControlTests
{
    [Theory]
    [InlineData(1f, 0f, 0f, "#FF0000")]
    [InlineData(0.486f, 0.42f, 1f, "#7C6BFF")]
    [InlineData(2f, -1f, 0.5f, "#FF0080")] // out of range is clamped
    public void Hex_formats_rgb(float r, float g, float b, string expected) =>
        Assert.Equal(expected, ColorControl.Hex(new Vector4(r, g, b, 1)));

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0.2f, 0.8f, 0.4f)]
    [InlineData(0.1f, 0.3f, 0.9f)]
    [InlineData(0.9f, 0.1f, 0.7f)]
    [InlineData(0.5f, 0.5f, 0.5f)]
    [InlineData(0f, 0f, 0f)]
    public void Hsv_round_trips(float r, float g, float b)
    {
        var colour = new Vector4(r, g, b, 0.6f);
        var (h, s, v) = ColorControl.ToHsv(colour);
        var back = ColorControl.FromHsv(h, s, v, colour.W);

        Assert.Equal(r, back.X, 3);
        Assert.Equal(g, back.Y, 3);
        Assert.Equal(b, back.Z, 3);
        Assert.Equal(0.6f, back.W);
    }
}
