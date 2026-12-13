namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to mark a copy as lost or as found (brief 031, rule 4).
/// </summary>
public enum SetCopyLostOutcome
{
    Changed = 1,

    /// <summary>The title has no copy with this number.</summary>
    CopyNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
