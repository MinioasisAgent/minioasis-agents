namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The seven limits and the fine cap of one patron type as Koha holds them. Each is null when Koha holds no usable
/// value for it (brief 004, part 3, "How the rules are read for the list"; brief 023, part 3; brief 051, rule 3).
/// </summary>
/// <param name="FineCap">
/// Koha's rule <c>overduefinescap</c> of the type's own entry, when it is an amount above 0.
/// </param>
public sealed record StoredPatronTypeLimits(
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay,
    int? ReservationsAllowed,
    int? PickupDays,
    decimal? FineCap = null)
{
    /// <summary>The limits of a patron type for which Koha holds no rules of its own.</summary>
    public static StoredPatronTypeLimits NotSet { get; } = new(null, null, null, null, null, null, null);
}
