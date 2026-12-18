namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// The body of <c>setPatronTypeLimits</c>, the contract's <c>PatronTypeLimits</c>. Application checks each limit in
/// the order of brief 004, part 3 (CD-002).
/// </summary>
internal sealed record PatronTypeLimitsRequestBody(
    decimal? BookLimit,
    decimal? LoanDays,
    decimal? Renewals,
    decimal? RenewalDays,
    decimal? FinePerDay,
    decimal? ReservationsAllowed,
    decimal? PickupDays);
