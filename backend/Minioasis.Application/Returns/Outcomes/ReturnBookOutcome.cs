namespace Minioasis.Application.Returns.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to return a book (brief 008, part 3, rule 3).
/// </summary>
public enum ReturnBookOutcome
{
    Returned = 1,
    BookNotFound,
    NotOnLoan,
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
