using Laniakea.Model;

namespace Laniakea.Tests;

public class KeyNamesTests
{
    [Theory]
    [InlineData(Key.Mouse5, "Mouse 5")]
    [InlineData(Key.Mouse1, "Mouse 1")]
    [InlineData(Key.PageUp, "Page Up")]
    [InlineData(Key.D3, "3")]
    [InlineData(Key.NumPad4, "Num 4")]
    [InlineData(Key.Escape, "Esc")]
    [InlineData(Key.None, "None")]
    public void Display_names(Key key, string name) => Assert.Equal(name, KeyNames.Display(key));

    [Theory]
    [InlineData(Key.Delete, "DEL")]
    [InlineData(Key.Insert, "INS")]
    [InlineData(Key.Mouse4, "M4")]
    [InlineData(Key.F5, "F5")]
    [InlineData(Key.PageDown, "PGDN")]
    public void Badge_names(Key key, string name) => Assert.Equal(name, KeyNames.Short(key));
}
