namespace Minioasis.Application.Renewals.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to renew a loan (brief 021, part 3). <see cref="NotOnLoan"/> is a loan that
/// the library system no longer holds (rule 5), and each refusal from <see cref="LimitReached"/> to
/// <see cref="Refused"/> is one row of the table of rule 6.
/// </summary>
public enum RenewLoanOutcome
{
    Renewed = 1,
    NotOnLoan,
    LimitReached,
    Reserved,
    Overdue,
    PatronBlocked,
    PatronOwes,
    TooSoon,
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
