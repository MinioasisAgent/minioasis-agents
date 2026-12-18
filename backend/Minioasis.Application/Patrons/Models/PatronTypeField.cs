namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The parts of a request about a patron type, in the order in which they are checked (brief 004, part 3; brief 023, part 2, step 10).
/// </summary>
public enum PatronTypeField
{
    Name = 1,
    BookLimit,
    EnrolmentFee,
    MembershipMonths,
    LoanDays,
    Renewals,
    RenewalDays,
    FinePerDay,
    ReservationsAllowed,
    PickupDays,
    Deposit,
}
