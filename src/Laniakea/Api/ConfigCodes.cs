using Laniakea.Configs;
using Laniakea.Lists;

namespace Laniakea;

/// <summary>
/// Settings as one short code to paste anywhere (Discord, a forum post), the
/// same codes as the Configs page's Export and Import:
/// <c>CFG1-&lt;app&gt;-&lt;data&gt;-&lt;checksum&gt;</c>. Reach it through
/// <see cref="LaniakeaApp{TSettings}.Config"/>.
/// <code>var code = menu.Config.ToCode();
/// var result = menu.Config.FromCode(text); // result.Applied, or result.Problem</code>
/// </summary>
public sealed class ConfigCodes
{
    private readonly ConfigSharing _sharing;
    private readonly Action<Action> _apply;

    internal ConfigCodes(ConfigSharing sharing, Action<Action> apply)
    {
        _sharing = sharing;
        _apply = apply;
    }

    /// <summary>
    /// The current settings as a code. Rows marked <see cref="NotSharedAttribute"/>
    /// are left out, and key binds too unless <paramref name="includeKeys"/>.
    /// Values are read as they are now; call it from a handler for an exact moment.
    /// </summary>
    /// <exception cref="InvalidOperationException">No settings can be shared or the code would exceed the import limits.</exception>
    public string ToCode(bool includeKeys = false) => _sharing.ToCode(includeKeys);

    /// <summary>
    /// Checks <paramref name="code"/> and, if it is good, applies it: between
    /// frames while the menu runs, every value kept in range, names this app
    /// doesn't have skipped, then saved. When the code is bad (another app's,
    /// cut off, damaged, over 64 KB), nothing changes and the result says why.
    /// Plain JSON from older versions' Export is read too.
    /// </summary>
    public ConfigResult FromCode(string code)
    {
        if (_sharing.Read(code, out var settings) is { } problem) return ConfigResult.Refused(problem);
        var import = _sharing.Prepare(settings);
        if (import.Edits.Count == 0)
            return ConfigResult.Refused(import.BlockedLists.Count > 0 ? ListProjection.LocalOnly : "No valid settings in this code match this menu.");
        var result = ConfigResult.Accepted();
        _apply(() =>
        {
            try { result.Complete(_sharing.Apply(import), settings.Count - import.Edits.Count); }
            catch (Exception error)
            {
                result.Fail(error.Message);
                throw;
            }
        });
        return result;
    }

    /// <summary>The labels of the settings <paramref name="code"/> would change, or an empty list if it is bad or changes nothing.</summary>
    public IReadOnlyList<string> Preview(string code) =>
        _sharing.Read(code, out var settings) is null ? _sharing.Preview(settings) : [];
}
