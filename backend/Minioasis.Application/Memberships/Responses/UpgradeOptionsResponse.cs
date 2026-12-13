using Minioasis.Application.Memberships.Models;

namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// The possible upgrades of a patron's membership (brief 029, part 3, <c>listUpgradeOptions</c>).
/// </summary>
/// <param name="UnavailableBecause">Why no upgrade is possible, or <c>null</c>.</param>
/// <param name="BookedPatronTypeId">The booked type when <paramref name="UnavailableBecause"/> is <c>TypeBooked</c>, otherwise <c>null</c>.</param>
/// <param name="BookedFrom">The day the booked type starts, or <c>null</c>.</param>
/// <param name="Options">
/// The upgrades in the order of the patron type list; empty when <paramref name="UnavailableBecause"/> is set or no
/// type counts as an upgrade.
/// </param>
public sealed record UpgradeOptionsResponse(
    UpgradeUnavailableReason? UnavailableBecause,
    string? BookedPatronTypeId,
    DateOnly? BookedFrom,
    IReadOnlyList<UpgradeOptionResponse> Options);
