namespace Minioasis.Application.Members.Models;

/// <summary>
/// The parts of a request about a member type, in the order in which they are checked (brief 004, part 3): the
/// body, then each field.
/// </summary>
public enum MemberTypeField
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
