using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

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

    /// <summary>When set, the read of the rules throws this failure after it is recorded.</summary>
    public KohaFailedException? RulesFailure
    {
        get; set;
    }

    /// <summary>When set, the create of a patron category throws this failure after it is recorded.</summary>
    public KohaFailedException? CreateFailure
    {
        get; set;
    }

    /// <summary>When set, the write of the rules throws this failure after it is recorded.</summary>
    public KohaFailedException? SetFailure
    {
        get; set;
    }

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
        calls.Add("categories");
        return Task.FromResult(Categories);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        calls.Add("rules");
        return RulesFailure is null ? Task.FromResult(Rules) : Task.FromException<IReadOnlyList<PatronTypeRuleEntry>>(RulesFailure);
    }

    public Task AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        calls.Add($"create {code}");
        CreatedType = patronType;
        return CreateFailure is null ? Task.CompletedTask : Task.FromException(CreateFailure);
    }

    public Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        decimal? fineCap,
        bool fineStopsAtPrice,
        CancellationToken cancellationToken)
    {
        calls.Add($"set {patronTypeCode}");
        SetLimits = limits;
        SetFineCap = fineCap;
        SetFineStopsAtPrice = fineStopsAtPrice;
        return SetFailure is null ? Task.CompletedTask : Task.FromException(SetFailure);
    }
}
