using System.Runtime.CompilerServices;

namespace Laniakea;

/// <summary>
/// The profile editor (name, tagline, picture) for a <see cref="UserProfile"/>
/// member. It takes the whole card, so put it first in its own section. The
/// first <c>[Profile]</c> in the settings class is also shown at the bottom of
/// the sidebar; clicking that card opens the editor.
/// </summary>
public sealed class ProfileAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : ControlAttribute(line, file)
{
    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        RequireType(valueType, typeof(UserProfile));
        return new ProfileControl();
    }
}
