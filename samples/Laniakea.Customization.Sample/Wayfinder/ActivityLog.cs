namespace Laniakea.Customization.Wayfinder;

public enum PickupCategory { CommonMaterial, RareMaterial, QuestItem }

/// <summary>One row of the log. Its texts are made once: a table asks for them every frame.</summary>
public sealed record Pickup(string Item, PickupCategory Category, int Quantity, string Time)
{
    public string CategoryText { get; } = ActivityLog.NameOf(Category);
    public string QuantityText { get; } = Quantity.ToString();
}

/// <summary>
/// The pickups. The table shows the rows and the chart counts them: there is one list and no
/// second set of numbers. It knows nothing about the menu and starts fresh every time.
/// </summary>
public sealed class ActivityLog
{
    private readonly List<Pickup> _rows =
    [
        new("Iron Ore", PickupCategory.CommonMaterial, 3, "00:41:52"),
        new("Moonleaf", PickupCategory.RareMaterial, 1, "00:40:18"),
        new("Oak Resin", PickupCategory.CommonMaterial, 2, "00:38:44"),
        new("Ancient Seal", PickupCategory.QuestItem, 1, "00:35:10"),
        new("Iron Ore", PickupCategory.CommonMaterial, 2, "00:31:06"),
    ];

    public IReadOnlyList<Pickup> Rows => _rows;

    public void AddSample() => _rows.Add(new Pickup("Iron Ore", PickupCategory.CommonMaterial, 1, "00:42:30"));

    public void Clear() => _rows.Clear();

    /// <summary>How many rows are in <paramref name="category"/>, counted now.</summary>
    public int CountOf(PickupCategory category)
    {
        var count = 0;
        foreach (var row in _rows)
            if (row.Category == category) count++;
        return count;
    }

    public static string NameOf(PickupCategory category) => category switch
    {
        PickupCategory.CommonMaterial => "Common material",
        PickupCategory.RareMaterial => "Rare material",
        _ => "Quest item",
    };
}
