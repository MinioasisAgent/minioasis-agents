namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to add a patron type: the eleven values as the client sent them, not yet validated. Each value is null
/// when the client's property was missing or null (brief 004, part 3).
/// </summary>
public sealed record AddPatronTypeRequest(
    string? Name,
    decimal? BookLimit,
    decimal? EnrolmentFee,
    decimal? MembershipMonths,
    decimal? LoanDays,
    decimal? Renewals,
    decimal? RenewalDays,
    decimal? FinePerDay,
    decimal? ReservationsAllowed,
    decimal? PickupDays,
    decimal? Deposit = null);
