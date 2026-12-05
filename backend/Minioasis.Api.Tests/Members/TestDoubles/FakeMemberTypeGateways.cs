using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Members.TestDoubles;

/// <summary>
/// The four gateways of member types, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakeMemberTypeGateways
    : IListPatronCategoriesGateway, IListMemberTypeLimitsGateway, IAddPatronCategoryGateway, ISetMemberTypeLimitsGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public ListGatewayResult<PatronCategory> Categories
    {
        get; set;
    } = ListGatewayResult<PatronCategory>.Listed(
    [
        new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
    ]);

    public ListGatewayResult<MemberTypeRuleEntry> Rules { get; set; } = ListGatewayResult<MemberTypeRuleEntry>.Listed([]);

    public MemberTypeWriteOutcome Created { get; set; } = MemberTypeWriteOutcome.Written;

    public MemberTypeWriteOutcome Set { get; set; } = MemberTypeWriteOutcome.Written;

    /// <summary>The calls in order: <c>categories</c>, <c>rules</c>, <c>create CODE</c>, and <c>set CODE</c>.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public NewMemberType? CreatedType
    {
        get; private set;
    }

    public MemberTypeLimits? SetLimits
    {
        get; private set;
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("categories");
        return Task.FromResult(Categories);
    }

    public Task<ListGatewayResult<MemberTypeRuleEntry>> ListMemberTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("rules");
        return Task.FromResult(Rules);
    }

    public Task<MemberTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewMemberType memberType,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"create {code}");
        CreatedType = memberType;
        return Task.FromResult(Created);
    }

    public Task<MemberTypeWriteOutcome> SetMemberTypeLimitsAsync(
        string memberTypeCode,
        MemberTypeLimits limits,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"set {memberTypeCode}");
        SetLimits = limits;
        return Task.FromResult(Set);
    }
}
