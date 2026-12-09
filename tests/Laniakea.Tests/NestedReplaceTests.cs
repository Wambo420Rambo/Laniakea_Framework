using Laniakea.Model;

namespace Laniakea.Tests;

/// <summary>Replacing a nested settings object keeps the menu on the new object.</summary>
public sealed class NestedReplaceTests
{
    public sealed class Aim
    {
        [Toggle] public bool On;
        [Slider(0, 100, ShowIf = nameof(On), OnChange = nameof(Moved))] public float Fov = 10;
        public int Moves;
        public void Moved() => Moves++;
    }

    private sealed class Settings
    {
        [Page("Main")]
        [Section("Aim")] public Aim Aim = new();
    }

    [Fact]
    public void Rows_conditions_and_callbacks_follow_a_replaced_nested_object()
    {
        var settings = new Settings();
        var rows = MenuModel.Build(settings).AllRows.Where(r => r.Member is not null).ToDictionary(r => r.Member!.Name);
        var fov = rows["Aim.Fov"];
        Assert.False(fov.Visible);

        var fresh = new Aim { On = true, Fov = 42 };
        settings.Aim = fresh;

        Assert.Equal(42f, fov.Member!.Get<float>());
        Assert.True(fov.Visible);
        fov.Member.Set(77f);
        fov.OnChange!(77f);
        Assert.Equal((77f, 1), (fresh.Fov, fresh.Moves));
        Assert.Same(fresh, rows["Aim.On"].Member!.Target);
    }
}
