using Minioasis.Application.Memberships.Models;

namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// The answer of an upgrade that recorded at least its first write (brief 029, part 3, and part 5).
/// </summary>
/// <param name="PatronTypeId">The new patron type.</param>
/// <param name="ExpiryDate">The expiration date after the upgrade.</param>
/// <param name="Amount">The amount charged, 0 when nothing was charged.</param>
/// <param name="StoppedAt">The write at which the upgrade stopped, or <c>null</c> when it finished.</param>
public sealed record UpgradeResponse(
    string PatronTypeId,
    DateOnly ExpiryDate,
    decimal Amount,
    MembershipPayment Payment,
    UpgradeStep? StoppedAt);
