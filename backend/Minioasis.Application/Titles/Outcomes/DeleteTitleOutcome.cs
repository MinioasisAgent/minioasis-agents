namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to delete a title (brief 014, rule 7).
/// </summary>
public enum DeleteTitleOutcome
{
    Deleted = 1,
    NotFound,
    HasCopies,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
