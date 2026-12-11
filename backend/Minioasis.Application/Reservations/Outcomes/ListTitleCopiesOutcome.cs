namespace Minioasis.Application.Reservations.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for the copies of a title (brief 023, part 3, rule 3).
/// </summary>
public enum ListTitleCopiesOutcome
{
    Listed = 1,
    TitleNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
