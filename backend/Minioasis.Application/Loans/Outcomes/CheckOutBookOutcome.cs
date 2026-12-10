namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to check out a book (brief 007, part 3). Each refusal from
/// <see cref="AlreadyOnLoan"/> to <see cref="Refused"/> is one row of the table of rule 4.
/// </summary>
public enum CheckOutBookOutcome
{
    CheckedOut = 1,
    ItemNotFound,
    AlreadyOnLoan,
    PatronExpired,
    PatronBlocked,
    PatronOwes,
    TooMany,
    OnLoanToAnother,
    Reserved,
    NotForLoan,
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
