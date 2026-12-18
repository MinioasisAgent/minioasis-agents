namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to set the limits of a patron type: its code from the address, and the seven limits as the client sent
/// them, not yet validated. Each limit is null when the client's property was missing or null (brief 004, part 3).
/// </summary>
public sealed record SetPatronTypeLimitsRequest(
    string? Id,
    decimal? BookLimit,
    decimal? LoanDays,
    decimal? Renewals,
    decimal? RenewalDays,
    decimal? FinePerDay,
    decimal? ReservationsAllowed,
    decimal? PickupDays);
