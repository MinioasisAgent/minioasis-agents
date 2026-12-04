namespace Minioasis.Application.Members.Models;

/// <summary>
/// The fields of a member type, in the order in which they are checked (brief 004, part 3).
/// </summary>
public enum MemberTypeField
{
    Name = 1,
    BookLimit,
    EnrolmentFee,
    MembershipMonths,
    LoanDays,
    Renewals,
    RenewalDays,
    FinePerDay,
}
