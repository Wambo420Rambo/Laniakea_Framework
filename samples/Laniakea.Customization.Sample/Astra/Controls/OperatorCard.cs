using System.Numerics;
using System.Runtime.CompilerServices;
using Laniakea.Rendering;

namespace Laniakea.Customization.Astra.Controls;

/// <summary>The Overview page's text: who, which preset, when it was saved, and Reset appearance.</summary>
public sealed class OperatorCardAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
    : ControlAttribute<OperatorCardControl>(line, file);

public sealed class OperatorCardControl : Control<AstraSettings>
{
    public override bool Wide => true;
    public override bool Saved => false;
    public override bool ReadOnly => true;

    public override float Height(Theme theme) => 462f;

    public override void Draw(ControlContext context, ref AstraSettings value)
    {
        var (theme, painter, bounds) = (context.Theme, context.Painter, context.Bounds);
        var (x, y) = (bounds.X, bounds.Y + 34f);

        // The name is the biggest text in the menu; everything else is quieter on purpose.
        painter.TextAt(new Vector2(x - 2f, y), "Operator", theme.Ink, 52f, outline: false);
        painter.Text(TextStyle.Body, new Rect(x, y + 66f, bounds.W, 24f), "Field Specialist", theme.Accent2);
        painter.Circle(new Vector2(x + 5f, y + 106f), 4f, theme.Ink3, 1.4f, 16);
        painter.Text(TextStyle.Caption, new Rect(x + 18f, y + 96f, bounds.W, 20f), "Offline demo", theme.Ink2);

        DrawFact(painter, theme, new Rect(x, y + 150f, bounds.W, 62f), "Active preset", value.ActivePreset);
        DrawFact(painter, theme, new Rect(x, y + 222f, bounds.W, 62f), "Last saved", value.LastSaved);

        if (!AstraButton.Draw(context, new Rect(x, y + 318f, bounds.W, 50f), "Reset appearance")) return;
        value.ResetAppearance();
        context.Changed(); // it changed other settings than this control's own: have them checked and saved
    }

    private static void DrawFact(Painter painter, Theme theme, Rect area, string label, string value)
    {
        painter.Line(area.Min, new Vector2(area.Right, area.Y), theme.Line2);
        painter.Text(TextStyle.Body, area, label, theme.Ink2);
        painter.TextAt(new Vector2(area.Right, area.Center.Y - 12f), value, theme.Ink, 22f, Align.Right, outline: false);
    }
}
