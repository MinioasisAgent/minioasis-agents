using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Fines.TestDoubles;

namespace Minioasis.Application.Tests.Memberships.TestDoubles;

/// <summary>
/// The membership gateway, answering with what the test sets and recording each call in order: <c>read</c>,
/// <c>book</c>, <c>update</c>, <c>remove</c>, and <c>save fee</c>; and, because <see cref="Accounts"/> shares the list,
/// the calls to the patron's account too.
/// </summary>
internal sealed class FakeMembershipGateway : IMembershipGateway
{
    public FakeMembershipGateway()
    {
        Accounts = new FakePatronAccountGateway(Calls);
        Accounts.HoldDeposit(50m);
    }

    /// <summary>The patron's account, with a deposit of 50 held, the deposit of the type <c>GOLD</c>, unless the test sets it.</summary>
    public FakePatronAccountGateway Accounts
    {
        get;
    }

    /// <summary>The membership that the read finds, or <see langword="null"/> when Koha has no such patron.</summary>
    public StoredMembership? Read { get; set; } = Membership(new DateOnly(2027, 6, 29));

    /// <summary>The calls, by their names in <see cref="Calls"/>, that throw the failure given.</summary>
    public Dictionary<string, KohaFailedException> Failures { get; } = [];

    public List<string> Calls { get; } = [];

    public int Writes => Calls.Count(call => call is not ("read" or "deposits" or "taken"));

    public PatronId? LastPatronId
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

    /// <summary>The attributes that the removals named, in order: a booking, the termination, or the fee paid.</summary>
    public List<int> RemovedAttributes { get; } = [];

    /// <summary>The fee paid that was saved, also when the save failed.</summary>
    public PaidFee? SavedFee
    {
        get; private set;
    }

    /// <summary>A membership of the type <c>GOLD</c> in the library <c>MAIN</c>.</summary>
    public static StoredMembership Membership(
        DateOnly expiryDate,
        string categoryCode = "GOLD",
        StoredBooking? booking = null,
        int? terminationId = null,
        StoredPaidFee? paidFee = null) =>
        new("Tan", "MAIN", categoryCode, expiryDate, booking, terminationId, paidFee);

    public Task<StoredMembership?> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record("read", patronId);
        return Task.FromResult(Read);
    }

    public Task BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        Record("book", patronId);
        Booked = (patronTypeId, from);
        return Task.CompletedTask;
    }

    public Task UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken)
    {
        Record("update", patronId);
        Updated = (stored, update);
        return Task.CompletedTask;
    }

    public Task RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken)
    {
        Record("remove", patronId);
        RemovedAttributes.Add(attributeId);
        return Task.CompletedTask;
    }

    public Task AddPaidFeeAsync(PatronId patronId, PaidFee paidFee, CancellationToken cancellationToken)
    {
        SavedFee = paidFee;
        Record("save fee", patronId);
        return Task.CompletedTask;
    }

    private void Record(string call, PatronId patronId)
    {
        Calls.Add(call);
        LastPatronId = patronId;
        if (Failures.TryGetValue(call, out var failure))
        {
            throw failure;
        }
    }
}
