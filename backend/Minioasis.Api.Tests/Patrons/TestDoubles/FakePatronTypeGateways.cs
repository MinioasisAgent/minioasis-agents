using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The four gateways of patron types, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakePatronTypeGateways
    : IListPatronCategoriesGateway, IListPatronTypeLimitsGateway, IAddPatronCategoryGateway, ISetPatronTypeLimitsGateway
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

    public ListGatewayResult<PatronTypeRuleEntry> Rules { get; set; } = ListGatewayResult<PatronTypeRuleEntry>.Listed([]);

    public PatronTypeWriteOutcome Created { get; set; } = PatronTypeWriteOutcome.Written;

    public PatronTypeWriteOutcome Set { get; set; } = PatronTypeWriteOutcome.Written;

    /// <summary>The calls in order: <c>categories</c>, <c>rules</c>, <c>create CODE</c>, and <c>set CODE</c>.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public NewPatronType? CreatedType
    {
        get; private set;
    }

    public PatronTypeLimits? SetLimits
    {
        get; private set;
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("categories");
        return Task.FromResult(Categories);
    }

    public Task<ListGatewayResult<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("rules");
        return Task.FromResult(Rules);
    }

    public Task<PatronTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"create {code}");
        CreatedType = patronType;
        return Task.FromResult(Created);
    }

    public Task<PatronTypeWriteOutcome> SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"set {patronTypeCode}");
        SetLimits = limits;
        return Task.FromResult(Set);
    }
}
