namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron type: its code, its name, its enrolment fee, the six values that brief 004 adds, the two that brief 023
/// adds, and the two fine caps and the two price limits of brief 051. Each of the ten numbers is null when Koha holds no
/// usable value for it.
/// </summary>
/// <param name="FineCap">The fine cap that Koha holds for the type (brief 051, rule 3).</param>
/// <param name="FineCapToSet">
/// The fine cap of brief 051, rule 1, from the deposit and the book limit that Koha holds, which a save of the type
/// sets.
/// </param>
/// <param name="FineStopsAtPrice">The price limit that Koha holds for the type (brief 051, rule 3).</param>
/// <param name="FineStopsAtPriceToSet">
/// The price limit of brief 051, rules 2 and 3, from the deposit and the book limit that Koha holds, which a save of the
/// type sets.
/// </param>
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
    decimal? FineCap,
    decimal? FineCapToSet,
    bool FineStopsAtPrice,
    bool FineStopsAtPriceToSet,
    int? ReservationsAllowed,
    int? PickupDays,
    DateOnly? NewMembershipEnd,
    int? Deposit = null);
