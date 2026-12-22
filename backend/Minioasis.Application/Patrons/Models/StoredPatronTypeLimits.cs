namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The seven limits, the fine cap, and the price limit of one patron type as Koha holds them. Each of the first eight is
/// null when Koha holds no usable value for it (brief 004, part 3, "How the rules are read for the list"; brief 023,
/// part 3; brief 051, rule 3).
/// </summary>
/// <param name="FineCap">
/// Koha's rule <c>overduefinescap</c> of the type's own entry, when it is an amount above 0.
/// </param>
/// <param name="FineStopsAtPrice">
/// Whether Koha's rule <c>cap_fine_to_replacement_price</c> of the type's own entry is the string <c>1</c> or the number
/// 1.
/// </param>
public sealed record StoredPatronTypeLimits(
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay,
    int? ReservationsAllowed,
    int? PickupDays,
    decimal? FineCap = null,
    bool FineStopsAtPrice = false)
{
    /// <summary>The limits of a patron type for which Koha holds no rules of its own.</summary>
    public static StoredPatronTypeLimits NotSet { get; } = new(null, null, null, null, null, null, null);
}
