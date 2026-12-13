using Minioasis.Application.Memberships.Models;

namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// The answer of a renewal that recorded at least its first write (brief 029, part 3, and part 5).
/// </summary>
/// <param name="ExpiryDate">The expiration date after the renewal: the last day of the new term.</param>
/// <param name="NextPatronTypeId">The patron type booked from a later day (rule 8), or <c>null</c>.</param>
/// <param name="NextPatronTypeFrom">The day the booked type starts, or <c>null</c>.</param>
/// <param name="Fee">The fee charged, 0 when nothing was charged.</param>
/// <param name="StoppedAt">The write at which the renewal stopped, or <c>null</c> when it finished.</param>
public sealed record RenewalResponse(
    DateOnly ExpiryDate,
    string? NextPatronTypeId,
    DateOnly? NextPatronTypeFrom,
    decimal Fee,
    MembershipPayment Payment,
    RenewalStep? StoppedAt);
