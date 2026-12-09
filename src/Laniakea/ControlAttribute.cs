using Laniakea.Model;

namespace Laniakea;

/// <summary>
/// Base class for every control attribute (<c>[Toggle]</c>, <c>[Slider]</c>, …).
/// A member with a control attribute becomes one row: label on the left,
/// control on the right. Custom controls derive from this too, paired with a
/// <see cref="Control{T}"/> that draws them.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public abstract class ControlAttribute(int line, string? file = null) : Attribute
{
    /// <summary>Row label. Defaults to the member name in words (<c>VisibleOnly</c> → "Visible only").</summary>
    public string? Label { get; set; }

    /// <summary>One line of help, shown when the mouse rests on the label, and found by search.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Shows the row only while a bool member is true: <c>ShowIf = nameof(Esp)</c>.
    /// Start with <c>!</c> for the opposite: <c>ShowIf = "!" + nameof(Esp)</c>.
    /// </summary>
    public string? ShowIf { get; set; }

    /// <summary>Like <see cref="ShowIf"/>, but the row stays visible, dimmed and locked, while the member is false.</summary>
    public string? EnableIf { get; set; }

    /// <summary>
    /// Moves the row under another row's options cog (⚙ beside that row's
    /// label): <c>OptionsOf = nameof(Esp)</c>. The options show, indented
    /// under it, while the cog is open.
    /// </summary>
    public string? OptionsOf { get; set; }

    /// <summary>
    /// A method of the settings class to call when this setting changes, from
    /// the menu or anywhere else: <c>OnChange = nameof(FovChanged)</c>. It may
    /// take no parameters or the new value (<c>void FovChanged(float fov)</c>).
    /// It runs on the menu's thread, so keep it quick.
    /// </summary>
    public string? OnChange { get; set; }

    /// <summary>Source line, filled in by the compiler. Rows appear in file order.</summary>
    public int Line { get; } = line;

    // Source file, filled in by the compiler: a partial class keeps each file\'s rows together.
    internal string? File { get; } = string.IsNullOrEmpty(file) ? null : file;

    /// <summary>
    /// Makes the control that draws this row. Called once per member when the
    /// menu is built; <paramref name="valueType"/> is the member's type.
    /// To reject a member, throw a <see cref="NotSupportedException"/> with a
    /// short reason; Laniakea UI adds which member it was and stops at start-up.
    /// </summary>
    public abstract Control CreateControl(Type valueType);

    /// <summary>
    /// Makes the control with the object the member belongs to in reach, for
    /// a control that reads other members (a dropdown whose items come from a
    /// property). By default it calls <see cref="CreateControl(Type)"/>.
    /// </summary>
    /// <param name="valueType">The member's type.</param>
    /// <param name="owner">The settings object (or nested settings object) the member is on.</param>
    public virtual Control CreateControl(Type valueType, object owner) => CreateControl(valueType);

    /// <summary>Rejects the member unless its type is one of <paramref name="allowed"/>.</summary>
    protected static void RequireType(Type valueType, params Type[] allowed)
    {
        if (allowed.Contains(valueType)) return;
        var names = string.Join(" or ", allowed.Select(TypeNames.Friendly));
        throw new NotSupportedException(
            $"needs {TypeNames.WithArticle(names)} member, but it is {TypeNames.WithArticle(TypeNames.Friendly(valueType))}");
    }
}

/// <summary>
/// The quickest way to add your own control: one line declares its attribute.
/// <code>public sealed class ColorWheelAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute&lt;ColorWheelControl&gt;(line, file);
/// [ColorWheel(Label = "Tint")] public Vector4 Tint = new(1, 0, 0, 1);</code>
/// Each row gets its own control. The member's type must be the control's <c>T</c>.
/// </summary>
/// <typeparam name="TControl">The control to draw, with a public parameterless constructor.</typeparam>
public abstract class ControlAttribute<TControl>(int line, string? file = null) : ControlAttribute(line, file) where TControl : Control, new()
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        var control = new TControl();
        if (control.ValueType is { } wanted) RequireType(valueType, wanted);
        return control;
    }
}
