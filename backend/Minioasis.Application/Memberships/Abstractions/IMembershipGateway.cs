using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Memberships.Abstractions;

/// <summary>
/// Reads a patron's membership, and makes the writes of an upgrade, a renewal, and the switch to a booked type in the
/// library system (brief 029, part 3). Each write is sent one time and is never repeated (EX-010). Cancellation by the
/// caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IMembershipGateway
{
    /// <summary>Returns the patron's membership, or <see cref="MembershipGatewayOutcome.NotFound"/>.</summary>
    Task<MembershipGatewayResult<StoredMembership>> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>Charges the patron <paramref name="amount"/> as <paramref name="kind"/>, and returns the new charge.</summary>
    Task<MembershipGatewayResult<ChargeId>> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken);

    /// <summary>Books the patron type <paramref name="patronTypeId"/> from <paramref name="from"/> (rule 7).</summary>
    Task<MembershipGatewayOutcome> BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken);

    /// <summary>
    /// Writes the values of <paramref name="update"/> to the patron's record, with the surname and the library of
    /// <paramref name="stored"/>, and keeps every other value and every attribute of the patron.
    /// </summary>
    Task<MembershipGatewayOutcome> UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken);

    /// <summary>
    /// Removes the stored attribute <paramref name="attributeId"/>: a booking (brief 029, rule 9) or the termination
    /// (brief 030, rule 8). An attribute that is already gone counts as removed.
    /// </summary>
    Task<MembershipGatewayOutcome> RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken);

    /// <summary>Records a payment of <paramref name="amount"/> for the one charge <paramref name="chargeId"/>.</summary>
    Task<MembershipGatewayOutcome> RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken);
}
