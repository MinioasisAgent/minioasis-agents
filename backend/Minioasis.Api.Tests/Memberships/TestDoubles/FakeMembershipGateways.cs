using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Tests.Memberships.TestDoubles;

/// <summary>
/// The gateways of the membership capability, answering with what the test sets and recording what reached them. Koha
/// holds the yearly types <c>GOLD</c> (100.00) and <c>PLAT</c> (150.00) unless the test sets others; patron 42 is
/// <c>GOLD</c> until 29/06/2027.
/// </summary>
internal sealed class FakeMembershipGateways : IListPatronCategoriesGateway, IMembershipGateway
{
    public StoredMembership Membership { get; set; } = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), null);

    public PatronCategory[] Types
    {
        get; set;
    } =
    [
        new PatronCategory("GOLD", "Gold", 100m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("PLAT", "Platinum", 150m, IsStaff: false, MembershipMonths: 12),
    ];

    public MembershipGatewayOutcome BookOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome UpdateOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome PayOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public MembershipGatewayOutcome RemoveOutcome { get; set; } = MembershipGatewayOutcome.Done;

    public List<string> Calls { get; } = [];

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ListGatewayResult<PatronCategory>.Listed(Types));

    public Task<MembershipGatewayResult<StoredMembership>> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record("read", patronId);
        return Task.FromResult(MembershipGatewayResult<StoredMembership>.Done(Membership));
    }

    public Task<MembershipGatewayResult<ChargeId>> ChargeAsync(PatronId patronId, MembershipCharge kind, decimal amount, CancellationToken cancellationToken)
    {
        Record($"charge {kind} {amount}", patronId);
        return Task.FromResult(MembershipGatewayResult<ChargeId>.Done(ChargeId.TryCreate("458", out var id) ? id : throw new InvalidOperationException()));
    }

    public Task<MembershipGatewayOutcome> BookPatronTypeAsync(PatronId patronId, string patronTypeId, DateOnly from, CancellationToken cancellationToken)
    {
        Record($"book {patronTypeId} {from:yyyy-MM-dd}", patronId);
        return Task.FromResult(BookOutcome);
    }

    public Task<MembershipGatewayOutcome> UpdateMembershipAsync(PatronId patronId, StoredMembership stored, MembershipUpdate update, CancellationToken cancellationToken)
    {
        Record($"update {update.CategoryCode} {update.ExpiryDate:yyyy-MM-dd}", patronId);
        return Task.FromResult(UpdateOutcome);
    }

    public Task<MembershipGatewayOutcome> RemoveAttributeAsync(PatronId patronId, int bookingId, CancellationToken cancellationToken)
    {
        Record($"remove {bookingId}", patronId);
        return Task.FromResult(RemoveOutcome);
    }

    public Task<MembershipGatewayOutcome> RecordPaymentAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken)
    {
        Record($"pay {chargeId} {amount}", patronId);
        return Task.FromResult(PayOutcome);
    }

    private void Record(string call, PatronId patronId)
    {
        Calls.Add(call);
        LastPatronId = patronId;
    }
}
