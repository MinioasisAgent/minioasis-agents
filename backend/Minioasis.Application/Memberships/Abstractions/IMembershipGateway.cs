using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Memberships.Abstractions;

/// <summary>
/// Reads a patron's membership, and makes the writes of an upgrade, a renewal, and the switch to a booked type in the
/// library system (brief 029, part 3). Each write is sent one time and is never repeated (EX-010). A failure of Koha is
/// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IMembershipGateway
{
    /// <summary>Returns the patron's membership, or <c>null</c> when the library system holds no such patron.</summary>
    Task<StoredMembership?> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>Charges the patron <paramref name="amount"/> as <paramref name="kind"/>, and returns the new charge.</summary>
    Task<ChargeId> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken);

    /// <summary>Books the patron type <paramref name="patronTypeId"/> from <paramref name="from"/> (rule 7).</summary>
    Task BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken);

    /// <summary>
    /// Writes the values of <paramref name="update"/> to the patron's record, with the surname and the library of
    /// <paramref name="stored"/>, and keeps every other value and every attribute of the patron.
    /// </summary>
    Task UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken);

    /// <summary>
    /// Removes the stored attribute <paramref name="attributeId"/>: a booking (brief 029, rule 9), the fee paid (brief
    /// 029, rule 11), or the termination (brief 030, rule 8). An attribute that is already gone counts as removed.
    /// </summary>
    Task RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the fee that the patron paid (rule 11). The library system holds one such entry for each patron, so an
    /// earlier entry must be removed first.
    /// </summary>
    Task AddPaidFeeAsync(PatronId patronId, PaidFee paidFee, CancellationToken cancellationToken);

    /// <summary>Records a payment of <paramref name="amount"/> for the one charge <paramref name="chargeId"/>.</summary>
    Task RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken);
}
