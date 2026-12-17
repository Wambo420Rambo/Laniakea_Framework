using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// An editable list: add, remove, drag to reorder, and an inline editor for
/// each item made from the item class's own attributes. The member must be a
/// <c>List&lt;T&gt;</c> of that class, which needs a parameterless constructor.
/// <code>[ListOf(typeof(Waypoint))] public List&lt;Waypoint&gt; Points = [];
///
/// public class Waypoint
/// {
///     [Text] public string Name = "New point";
///     [Slider(0, 100)] public float X, Y;
/// }</code>
/// </summary>
public sealed class ListOfAttribute : ControlAttribute
{
    internal const int MaxEditorDepth = 16;

    /// <param name="itemType">The class each item is.</param>
    /// <param name="line">Filled in by the compiler.</param>
    public ListOfAttribute(Type itemType, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : base(line, file) => ItemType = itemType;

    /// <summary>The class each item is.</summary>
    public Type ItemType { get; }

    /// <summary>
    /// A string member of the item shown as its title in the list. When not
    /// set, a member called Name or Title is used, else "Item 1", "Item 2"...
    /// </summary>
    public string? TitleFrom { get; set; }

    /// <summary>Most items the user can add (0: no limit).</summary>
    public int Max { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType) => CreateChecked(valueType, []);

    // Validate sample items at start-up. The path is scoped to the current
    // build so independent lists and concurrent menu creation do not interfere.
    internal Control CreateChecked(Type valueType, HashSet<Type> path)
    {
        if (!ItemType.IsClass || !Model.Shapes.CanCreate(ItemType))
            throw new NotSupportedException($"needs an item class with a parameterless constructor, but {ItemType.Name} has none");
        var list = Model.TypeOps.ListOf(ItemType);
        RequireType(valueType, list.Type);
        if (path.Count >= MaxEditorDepth)
            throw new NotSupportedException($"nested ListOf editors are more than {MaxEditorDepth} levels deep");
        if (!path.Add(ItemType))
            throw new NotSupportedException($"recursive ListOf item type {ItemType.Name} is not supported");
        try
        {
            var control = list.ListControl(TitleFrom, Max)!;
            _ = Model.MenuModel.Build(Model.Shapes.Create(ItemType), listPath: path);
            return control;
        }
        finally { path.Remove(ItemType); }
    }
}
