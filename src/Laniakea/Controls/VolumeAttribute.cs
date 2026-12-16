using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// A master volume slider (0 to 100 %) on a float member from 0 to 1. Whatever
/// it is set to, loaded from the file or a config, becomes <see cref="Sound.Master"/>.
/// <code>[Volume] public float Volume = 0.8f;</code>
/// </summary>
public sealed class VolumeAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(float));
        return new VolumeControl();
    }
}

/// <summary>The control behind <see cref="VolumeAttribute"/>: a percent slider that sets <see cref="Sound.Master"/>.</summary>
internal sealed class VolumeControl : Control<float>
{
    private readonly FloatSliderControl _slider = new(new SliderRange(0f, 1f, 0.05f, "0%", ""));

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref float value)
    {
        _slider.Draw(context, ref value);
        Sanitize(ref value);
    }

    internal override void NormalizePreview(ref float value) =>
        value = Math.Clamp(float.IsFinite(value) ? value : 1f, 0f, 1f);

    /// <inheritdoc/>
    public override void Sanitize(ref float value)
    {
        NormalizePreview(ref value);
        Sound.Master = value;
    }
}
