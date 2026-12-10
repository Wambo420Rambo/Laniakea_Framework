using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Wayfinder.Controls;

/// <summary>Shows the HUD as the settings have it: <c>[HudPreview] public WorldSettings Preview => this;</c>.</summary>
public sealed class HudPreviewAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<HudPreviewControl>(line, file);

/// <summary>A view in an attribute page: it reads the settings and never changes or saves anything.</summary>
public sealed class HudPreviewControl : Control<WorldSettings>
{
    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true;

    public override float Height(Theme theme) => 478f;

    public override void Draw(ControlContext context, ref WorldSettings world) =>
        HudView.DrawScene(context.Painter, context.Theme, context.Bounds.Inset(1f), world, context.Theme.AccentLine);
}
