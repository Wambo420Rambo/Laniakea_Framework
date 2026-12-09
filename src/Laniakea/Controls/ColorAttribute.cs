using System.Numerics;
using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>Colour swatch and picker for a <c>Vector4</c> (RGBA, 0–1).</summary>
public sealed class ColorAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(Vector4));
        return new ColorControl();
    }
}
