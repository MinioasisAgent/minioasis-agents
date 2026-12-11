namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The seven limits of one patron type as Koha holds them. Each is null when Koha holds no usable value for it
/// (brief 004, part 3, "How the rules are read for the list"; brief 023, part 3).
/// </summary>
public sealed record StoredPatronTypeLimits(
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay,
    int? ReservationsAllowed,
    int? PickupDays)
{
    /// <summary>The limits of a patron type for which Koha holds no rules of its own.</summary>
    public static StoredPatronTypeLimits NotSet { get; } = new(null, null, null, null, null, null, null);
}
