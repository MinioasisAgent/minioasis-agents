namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The parts of a request about a patron type, in the order in which they are checked (brief 004, part 3): the
/// body, then each field.
/// </summary>
public enum PatronTypeField
{
    Body = 1,
    Name,
    BookLimit,
    EnrolmentFee,
    MembershipMonths,
    LoanDays,
    Renewals,
    RenewalDays,
    FinePerDay,
}
