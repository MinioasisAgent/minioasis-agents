namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron type: its code, its name, its enrolment fee, the six values that brief 004 adds, and the two that brief
/// 023 adds. Each of the eight is null when Koha holds no usable value for it.
/// </summary>
/// <param name="NewMembershipEnd">
/// The expiration date of a patron added today with this type, or null when its membership length is neither 1 nor
/// 12 months (brief 028, rule 5).
/// </param>
/// <param name="Deposit">The deposit, or null when Koha holds none (brief 030, rule 1).</param>
public sealed record PatronTypeResponse(
    string Id,
    string Name,
    decimal EnrolmentFee,
    int? MembershipMonths,
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay,
    int? ReservationsAllowed,
    int? PickupDays,
    DateOnly? NewMembershipEnd,
    int? Deposit = null);
