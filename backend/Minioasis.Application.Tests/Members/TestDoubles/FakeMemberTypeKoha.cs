using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

/// <summary>
/// The four gateways of member types, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakeMemberTypeKoha
    : IListPatronCategoriesGateway, IListMemberTypeLimitsGateway, IAddPatronCategoryGateway, ISetMemberTypeLimitsGateway
{
    private readonly List<string> calls = [];

    public FakeMemberTypeKoha(params PatronCategory[] categories)
    {
        Categories = ListGatewayResult<PatronCategory>.Listed(categories);
    }

    public ListGatewayResult<PatronCategory> Categories
    {
        get; set;
    }

    public ListGatewayResult<MemberTypeRuleEntry> Rules { get; set; } = ListGatewayResult<MemberTypeRuleEntry>.Listed([]);

    public MemberTypeWriteOutcome Created { get; set; } = MemberTypeWriteOutcome.Written;

    public MemberTypeWriteOutcome Set { get; set; } = MemberTypeWriteOutcome.Written;

    /// <summary>The calls in order: <c>categories</c>, <c>rules</c>, <c>create CODE</c>, and <c>set CODE</c>.</summary>
    public IReadOnlyList<string> Calls => calls;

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
        calls.Add("categories");
        return Task.FromResult(Categories);
    }

    public Task<ListGatewayResult<MemberTypeRuleEntry>> ListMemberTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Add("rules");
        return Task.FromResult(Rules);
    }

    public Task<MemberTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewMemberType memberType,
        CancellationToken cancellationToken)
    {
        calls.Add($"create {code}");
        CreatedType = memberType;
        return Task.FromResult(Created);
    }

    public Task<MemberTypeWriteOutcome> SetMemberTypeLimitsAsync(
        string memberTypeCode,
        MemberTypeLimits limits,
        CancellationToken cancellationToken)
    {
        calls.Add($"set {memberTypeCode}");
        SetLimits = limits;
        return Task.FromResult(Set);
    }
}
