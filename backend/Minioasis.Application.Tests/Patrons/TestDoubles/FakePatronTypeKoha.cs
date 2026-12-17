using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>
/// The four gateways of patron types, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakePatronTypeKoha
    : IListPatronCategoriesGateway, IListPatronTypeLimitsGateway, IAddPatronCategoryGateway, ISetPatronTypeLimitsGateway
{
    private readonly List<string> calls = [];

    public FakePatronTypeKoha(params PatronCategory[] categories)
    {
        Categories = categories;
    }

    public IReadOnlyList<PatronCategory> Categories
    {
        get; set;
    }

    public IReadOnlyList<PatronTypeRuleEntry> Rules { get; set; } = [];

    /// <summary>The calls in order: <c>categories</c>, <c>rules</c>, <c>create CODE</c>, and <c>set CODE</c>.</summary>
    public IReadOnlyList<string> Calls => calls;

    public NewPatronType? CreatedType
    {
        get; private set;
    }

    public PatronTypeLimits? SetLimits
    {
        get; private set;
    }

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        calls.Add("categories");
        return Task.FromResult(Categories);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Add("rules");
        return Task.FromResult(Rules);
    }

    public Task AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        calls.Add($"create {code}");
        CreatedType = patronType;
        return Task.CompletedTask;
    }

    public Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        CancellationToken cancellationToken)
    {
        calls.Add($"set {patronTypeCode}");
        SetLimits = limits;
        return Task.CompletedTask;
    }
}
