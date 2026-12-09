using Laniakea.Model;

namespace Laniakea.Tests;

public class LabelsTests
{
    [Theory]
    [InlineData("VisibleOnly", "Visible only")]
    [InlineData("AimKey", "Aim key")]
    [InlineData("Enabled", "Enabled")]
    [InlineData("EspColor", "Esp color")]
    [InlineData("ESPColor", "ESP color")]
    [InlineData("_fov", "Fov")]
    [InlineData("fov", "Fov")]
    [InlineData("Max_Distance", "Max distance")]
    [InlineData("Slot2Key", "Slot2 key")]
    public void Member_names_become_labels(string name, string label) =>
        Assert.Equal(label, Labels.FromName(name));
}
