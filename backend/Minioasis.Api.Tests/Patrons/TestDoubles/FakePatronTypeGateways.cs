using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The four gateways of patron types, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakePatronTypeGateways
    : IListPatronCategoriesGateway, IListPatronTypeLimitsGateway, IAddPatronCategoryGateway, ISetPatronTypeLimitsGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public IReadOnlyList<PatronCategory> Categories
    {
        get; set;
    } =
    [
        new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
    ];

    public IReadOnlyList<PatronTypeRuleEntry> Rules { get; set; } = [];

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

    /// <summary>The fine cap of the write of the rules, null when it removed the type's own cap.</summary>
    public decimal? SetFineCap
    {
        get; private set;
    }

    /// <summary>The price limit of the write of the rules.</summary>
    public bool? SetFineStopsAtPrice
    {
        get; private set;
    }

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("categories");
        return Task.FromResult(Categories);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("rules");
        return Task.FromResult(Rules);
    }

    public Task AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"create {code}");
        CreatedType = patronType;
        return Task.CompletedTask;
    }

    public Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        decimal? fineCap,
        bool fineStopsAtPrice,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"set {patronTypeCode}");
        SetLimits = limits;
        SetFineCap = fineCap;
        SetFineStopsAtPrice = fineStopsAtPrice;
        return Task.CompletedTask;
    }
}
