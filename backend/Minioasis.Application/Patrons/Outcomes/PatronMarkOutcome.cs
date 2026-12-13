namespace Minioasis.Application.Patrons.Outcomes;

/// <summary>
/// What can happen when the library system stores or deletes a mark on a patron (brief 030, rules 5 and 6).
/// </summary>
public enum PatronMarkOutcome
{
    Done = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
