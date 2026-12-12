using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Memberships.TestDoubles;

/// <summary>
/// The membership gateway, answering with what the test sets and recording each call in order: <c>read</c>,
/// <c>charge</c>, <c>book</c>, <c>update</c>, <c>remove</c>, and <c>pay</c>.
/// </summary>
internal sealed class FakeMembershipGateway : IMembershipGateway
{
    public const int ChargeNumber = 458;

    public MembershipGatewayResult<StoredMembership> Read
    {
        get; set;
    } =
        MembershipGatewayResult<StoredMembership>.Done(Membership(new DateOnly(2027, 6, 29)));

    public MembershipGatewayOutcome ChargeOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome BookOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome UpdateOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome RemoveOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome PayOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public List<string> Calls { get; } = [];

    public int Writes => Calls.Count(call => call != "read");

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public (MembershipCharge Kind, decimal Amount)? Charged
    {
        get; private set;
    }

    public (string PatronTypeId, DateOnly From)? Booked
    {
        get; private set;
    }

    public (StoredMembership Stored, MembershipUpdate Update)? Updated
    {
        get; private set;
    }

    /// <summary>The attribute that the last removal named: a booking or the termination.</summary>
    public int? RemovedBooking
    {
        get; private set;
    }

    public (ChargeId Charge, decimal Amount)? Paid
    {
        get; private set;
    }

    /// <summary>A membership of the type <c>GOLD</c> in the library <c>MAIN</c>.</summary>
    public static StoredMembership Membership(
        DateOnly expiryDate,
        string categoryCode = "GOLD",
        StoredBooking? booking = null,
        int? terminationId = null) =>
        new("Tan", "MAIN", categoryCode, expiryDate, booking, terminationId);

    public Task<MembershipGatewayResult<StoredMembership>> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record("read", patronId);
        return Task.FromResult(Read);
    }

    public Task<MembershipGatewayResult<ChargeId>> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken)
    {
        Record("charge", patronId);
        Charged = (kind, amount);
        return Task.FromResult(ChargeOutcome == MembershipGatewayOutcome.Done
            ? MembershipGatewayResult<ChargeId>.Done(ChargeId.TryCreate(ChargeNumber.ToString(System.Globalization.CultureInfo.InvariantCulture), out var id) ? id : throw new InvalidOperationException())
            : MembershipGatewayResult<ChargeId>.Failed(ChargeOutcome));
    }

    public Task<MembershipGatewayOutcome> BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        Record("book", patronId);
        Booked = (patronTypeId, from);
        return Task.FromResult(BookOutcome);
    }

    public Task<MembershipGatewayOutcome> UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken)
    {
        Record("update", patronId);
        Updated = (stored, update);
        return Task.FromResult(UpdateOutcome);
    }

    public Task<MembershipGatewayOutcome> RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken)
    {
        Record("remove", patronId);
        RemovedBooking = attributeId;
        return Task.FromResult(RemoveOutcome);
    }

    public Task<MembershipGatewayOutcome> RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        Record("pay", patronId);
        Paid = (chargeId, amount);
        return Task.FromResult(PayOutcome);
    }

    private void Record(string call, PatronId patronId)
    {
        Calls.Add(call);
        LastPatronId = patronId;
    }
}
