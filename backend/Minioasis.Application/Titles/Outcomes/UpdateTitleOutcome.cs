namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to save a title's record, or the material type of one of its copies
/// (brief 014, rule 8).
/// </summary>
public enum UpdateTitleOutcome
{
    Updated = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
