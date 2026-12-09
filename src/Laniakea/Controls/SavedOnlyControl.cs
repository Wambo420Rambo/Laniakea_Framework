namespace Laniakea.Controls;

/// <summary>The "control" behind <see cref="SavedAttribute"/>: saved and loaded like any row, never drawn.</summary>
internal sealed class SavedOnlyControl<T> : Control<T>
{
    public override bool Hidden => true;

    public override float Height(Theme theme) => 0f;

    public override void Draw(ControlContext context, ref T value) { }
}
