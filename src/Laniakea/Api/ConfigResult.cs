namespace Laniakea;

/// <summary>
/// What <see cref="ConfigCodes.FromCode"/> did: applied the code, or why not.
/// <code>var result = menu.Config.FromCode(text);
/// if (!result.Applied) LaniakeaMenu.Notify(result.Problem!, NoticeKind.Error);</code>
/// </summary>
public sealed class ConfigResult
{
    private ConfigResult(string? problem) => Problem = problem;

    internal static ConfigResult Done { get; } = new(null);

    internal static ConfigResult Refused(string problem) => new(problem);

    /// <summary>True when the code was good and is being applied.</summary>
    public bool Applied => Problem is null;

    /// <summary>What is wrong with the code (another app's, cut off, damaged, too big), or null when it was applied.</summary>
    public string? Problem { get; }

    /// <inheritdoc/>
    public override string ToString() => Problem ?? "Applied";
}
