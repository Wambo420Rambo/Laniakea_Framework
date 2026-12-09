namespace Laniakea;

/// <summary>The colour of a notification's marker: <c>LaniakeaMenu.Notify("Saved", NoticeKind.Success)</c>.</summary>
public enum NoticeKind
{
    /// <summary>Accent colour.</summary>
    Info,

    /// <summary>Green.</summary>
    Success,

    /// <summary>Red. Shown even when the Theme page turns notifications off.</summary>
    Error,
}
