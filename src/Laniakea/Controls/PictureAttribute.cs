using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// Picks a picture file for a <c>string</c> member: a thumbnail, "Choose" and
/// a remove button. The picked file is copied next to the exe as
/// <c>app-&lt;member&gt;.&lt;ext&gt;</c> and the member holds that file name
/// (null when there is no picture). PNG, JPG, BMP or GIF up to 16 MB.
/// </summary>
public sealed class PictureAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(string));
        return new PictureControl();
    }
}
