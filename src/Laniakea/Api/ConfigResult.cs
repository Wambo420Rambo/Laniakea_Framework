namespace Laniakea;

/// <summary>
/// What <see cref="ConfigCodes.FromCode"/> did: applied the code, or why not.
/// <code>var result = menu.Config.FromCode(text);
/// if (!result.Applied) LaniakeaMenu.Notify(result.Problem!, NoticeKind.Error);</code>
/// </summary>
public sealed class ConfigResult
{
    private ConfigResult(string? problem) => _problem = problem;

    private volatile string _state = "Queued";
    private volatile string? _problem;
    internal static ConfigResult Accepted() => new(null);

    internal void Complete(int changed, int skipped) => _state = skipped > 0
        ? $"Applied {changed}, skipped {skipped}" : changed > 0 ? "Applied" : "Unchanged";

    internal void Fail(string problem) => _problem = problem;

    internal static ConfigResult Refused(string problem) => new(problem);

    /// <summary>True for accepted codes, including queued work. ToString reports progress.</summary>
    public bool Applied => Problem is null;

    /// <summary>What is wrong with the code (another app's, cut off, damaged, too big), or null when accepted.</summary>
    public string? Problem => _problem;

    /// <summary>Queued, Unchanged, Applied (including skipped counts), or the failure message.</summary>
    public override string ToString() => Problem ?? _state;
}
