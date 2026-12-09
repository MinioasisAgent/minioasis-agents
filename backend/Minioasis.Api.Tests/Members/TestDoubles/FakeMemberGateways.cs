using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;

namespace Minioasis.Api.Tests.Members.TestDoubles;

/// <summary>
/// The four gateways of add member, and the read of the circulation rules that the list of member types also makes
/// since brief 004, the search of brief 006, and the read and the change of brief 009, answering with what the test sets
/// and recording each call.
/// </summary>
internal sealed class FakeMemberGateways
    : IListPatronCategoriesGateway, IListMemberGroupsGateway, IAddMemberGateway, IGetMemberGateway, IListMemberTypeLimitsGateway,
    ISearchMembersGateway, IUpdateMemberGateway
{
    private int calls;
    private int ruleReads;

    public ListGatewayResult<PatronCategory> Categories
    {
        get; set;
    } = ListGatewayResult<PatronCategory>.Listed(
    [
        new PatronCategory("M3", "Member 3", 0m, IsStaff: false),
        new PatronCategory("FEE", "Paying member", 30m, IsStaff: false),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
    ]);

    public ListGatewayResult<GroupValue> Groups
    {
        get; set;
    } = ListGatewayResult<GroupValue>.Listed(
    [
        new GroupValue("FAMILY", "Family"),
        new GroupValue("SINGLE", "Single"),
    ]);

    public AddMemberGatewayResult Added
    {
        get; set;
    } = AddMemberGatewayResult.Added(
        new AddedMember(Id(42), "1043", "Mei Ling", "Tan"));

    public EnrolmentFeePayment Payment { get; set; } = EnrolmentFeePayment.Recorded;

    public GetMemberGatewayResult Member { get; set; } = GetMemberGatewayResult.Failed(GetMemberOutcome.NotFound);

    /// <summary>The rules of the member types, none by default (brief 004).</summary>
    public ListGatewayResult<MemberTypeRuleEntry> Rules { get; set; } = ListGatewayResult<MemberTypeRuleEntry>.Listed([]);

    /// <summary>The answer to a search (brief 006), no member by default.</summary>
    public SearchMembersGatewayResult Search { get; set; } = SearchMembersGatewayResult.Listed(0, []);

    /// <summary>The patron that the read before an edit finds (brief 009), a member of the type M3 by default.</summary>
    public StoredMemberGatewayResult Stored
    {
        get; set;
    } = StoredMemberGatewayResult.Found(new StoredMember("M3", "MAIN"));

    /// <summary>The outcome of the change of a member (brief 009).</summary>
    public UpdateMemberOutcome Updated { get; set; } = UpdateMemberOutcome.Updated;

    /// <summary>The member, the number, and the library of the last change.</summary>
    public (MemberId Id, NewMember Member, string LibraryCode)? LastUpdate
    {
        get; private set;
    }

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    /// <summary>The number of reads of the circulation rules.</summary>
    public int RuleReads => ruleReads;

    public NewMember? LastNewMember
    {
        get; private set;
    }

    public MemberId? LastMemberId
    {
        get; private set;
    }

    public decimal? LastPaymentAmount
    {
        get; private set;
    }

    public MemberSearch? LastSearch
    {
        get; private set;
    }

    public IReadOnlyCollection<string>? LastExcludedCategoryCodes
    {
        get; private set;
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Categories);
    }

    public Task<ListGatewayResult<GroupValue>> ListMemberGroupsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Groups);
    }

    public Task<AddMemberGatewayResult> AddMemberAsync(NewMember member, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastNewMember = member;
        return Task.FromResult(Added);
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        MemberId memberId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPaymentAmount = amount;
        return Task.FromResult(Payment);
    }

    public Task<GetMemberGatewayResult> GetMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
        return Task.FromResult(Member);
    }

    public Task<ListGatewayResult<MemberTypeRuleEntry>> ListMemberTypeLimitsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref ruleReads);
        return Task.FromResult(Rules);
    }

    public Task<SearchMembersGatewayResult> SearchMembersAsync(
        MemberSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        int limit,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        return Task.FromResult(Search);
    }

    public Task<StoredMemberGatewayResult> ReadMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
        return Task.FromResult(Stored);
    }

    public Task<UpdateMemberOutcome> UpdateMemberAsync(
        MemberId memberId,
        NewMember member,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastUpdate = (memberId, member, libraryCode);
        return Task.FromResult(Updated);
    }

    public static MemberId Id(int value) =>
        MemberId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
