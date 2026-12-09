namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to create a title (brief 013, rule 10).
/// </summary>
public enum AddTitleOutcome
{
    Added = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
