namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to lend a book (brief 007, part 3). Each refusal from
/// <see cref="AlreadyOnLoan"/> to <see cref="Refused"/> is one row of the table of rule 4.
/// </summary>
public enum LendBookOutcome
{
    Lent = 1,
    ItemNotFound,
    AlreadyOnLoan,
    MemberExpired,
    MemberBlocked,
    MemberOwes,
    TooMany,
    OnLoanToAnother,
    Reserved,
    NotForLoan,
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
