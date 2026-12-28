using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Api.Tests.Memberships.TestDoubles;

/// <summary>
/// The gateways of the membership capability, answering with what the test sets and recording what reached them. Koha
/// holds the yearly types <c>GOLD</c> (100.00) and <c>PLAT</c> (150.00) unless the test sets others; patron 42 is
/// <c>GOLD</c> until 29/06/2027.
/// </summary>
internal sealed class FakeMembershipGateways : IListPatronCategoriesGateway, IMembershipGateway
{
    /// <summary>The membership that the read returns; <c>null</c> is a patron that Koha does not have.</summary>
    public StoredMembership? Membership { get; set; } = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), null);

    public IReadOnlyList<PatronCategory> Types
    {
        get; set;
    } =
    [
        new PatronCategory("GOLD", "Gold", 100m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("PLAT", "Platinum", 150m, IsStaff: false, MembershipMonths: 12),
    ];

    /// <summary>The failure that the book step throws; <c>null</c> is a step that succeeds.</summary>
    public KohaFailedException? BookFailure
    {
        get; set;
    }

    /// <summary>The failure that the update step throws; <c>null</c> is a step that succeeds.</summary>
    public KohaFailedException? UpdateFailure
    {
        get; set;
    }

    /// <summary>The failure that the pay step throws; <c>null</c> is a step that succeeds.</summary>
    public KohaFailedException? PayFailure
    {
        get; set;
    }

    /// <summary>The failure that the remove step throws; <c>null</c> is a step that succeeds.</summary>
    public KohaFailedException? RemoveFailure
    {
        get; set;
    }

    /// <summary>The failure that the save of the fee paid throws; <c>null</c> is a save that succeeds.</summary>
    public KohaFailedException? SaveFeeFailure
    {
        get; set;
    }

    public List<string> Calls { get; } = [];

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Types);

    public Task<StoredMembership?> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record("read", patronId);
        return Task.FromResult(Membership);
    }

    public Task<ChargeId> ChargeAsync(PatronId patronId, MembershipCharge kind, decimal amount, CancellationToken cancellationToken)
    {
        Record($"charge {kind} {amount}", patronId);
        return Task.FromResult(ChargeId.TryCreate("458", out var id) ? id : throw new InvalidOperationException());
    }

    public Task BookPatronTypeAsync(PatronId patronId, string patronTypeId, DateOnly from, CancellationToken cancellationToken)
    {
        Record($"book {patronTypeId} {from:yyyy-MM-dd}", patronId);
        return Step(BookFailure);
    }

    public Task UpdateMembershipAsync(PatronId patronId, StoredMembership stored, MembershipUpdate update, CancellationToken cancellationToken)
    {
        Record($"update {update.CategoryCode} {update.ExpiryDate:yyyy-MM-dd}", patronId);
        return Step(UpdateFailure);
    }

    public Task RemoveAttributeAsync(PatronId patronId, int bookingId, CancellationToken cancellationToken)
    {
        Record($"remove {bookingId}", patronId);
        return Step(RemoveFailure);
    }

    public Task RecordPaymentAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken)
    {
        Record($"pay {chargeId} {amount}", patronId);
        return Step(PayFailure);
    }

    public Task AddPaidFeeAsync(PatronId patronId, PaidFee paidFee, CancellationToken cancellationToken)
    {
        Record($"save fee {paidFee.PatronTypeId} {paidFee.Fee}", patronId);
        return Step(SaveFeeFailure);
    }

    private static Task Step(KohaFailedException? failure) =>
        failure is null ? Task.CompletedTask : Task.FromException(failure);

    private void Record(string call, PatronId patronId)
    {
        Calls.Add(call);
        LastPatronId = patronId;
    }
}
