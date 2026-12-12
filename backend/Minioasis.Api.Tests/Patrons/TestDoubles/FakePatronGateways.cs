using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The four gateways of add patron, and the read of the circulation rules that the list of patron types also makes
/// since brief 004, the search of brief 006, and the read and the change of brief 009, answering with what the test sets
/// and recording each call.
/// </summary>
internal sealed class FakePatronGateways
    : IListPatronCategoriesGateway, IListPatronGroupsGateway, IAddPatronGateway, IGetPatronGateway, IListPatronTypeLimitsGateway,
    ISearchPatronsGateway, IUpdatePatronGateway
{
    private int calls;
    private int ruleReads;

    public ListGatewayResult<PatronCategory> Categories
    {
        get; set;
    } = ListGatewayResult<PatronCategory>.Listed(
    [
        new PatronCategory("M3", "Patron 3", 0m, IsStaff: false),
        new PatronCategory("FEE", "Paying patron", 30m, IsStaff: false),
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

    public AddPatronGatewayResult Added
    {
        get; set;
    } = AddPatronGatewayResult.Added(
        new AddedPatron(Id(42), "1043", "Mei Ling", "Tan"));

    public EnrolmentFeePayment Payment { get; set; } = EnrolmentFeePayment.Recorded;

    public GetPatronGatewayResult Patron { get; set; } = GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound);

    /// <summary>The rules of the patron types, none by default (brief 004).</summary>
    public ListGatewayResult<PatronTypeRuleEntry> Rules { get; set; } = ListGatewayResult<PatronTypeRuleEntry>.Listed([]);

    /// <summary>The answer to a search (brief 006), no patron by default.</summary>
    public SearchPatronsGatewayResult Search { get; set; } = SearchPatronsGatewayResult.Listed(0, []);

    /// <summary>The patron that the read before an edit finds (brief 009), a patron of the type M3 by default.</summary>
    public StoredPatronGatewayResult Stored
    {
        get; set;
    } = StoredPatronGatewayResult.Found(new StoredPatron("M3", "MAIN"));

    /// <summary>The outcome of the change of a patron (brief 009).</summary>
    public UpdatePatronOutcome Updated { get; set; } = UpdatePatronOutcome.Updated;

    /// <summary>The patron, the number, and the library of the last change.</summary>
    public (PatronId Id, NewPatron Patron, string LibraryCode)? LastUpdate
    {
        get; private set;
    }

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    /// <summary>The number of reads of the circulation rules.</summary>
    public int RuleReads => ruleReads;

    public NewPatron? LastNewPatron
    {
        get; private set;
    }

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public decimal? LastPaymentAmount
    {
        get; private set;
    }

    public PatronSearch? LastSearch
    {
        get; private set;
    }

    /// <summary>The last advanced search of brief 025.</summary>
    public PatronAdvancedSearch? LastAdvancedSearch
    {
        get; private set;
    }

    public IReadOnlyCollection<string>? LastExcludedCategoryCodes
    {
        get; private set;
    }

    public PatronOrder? LastOrder
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Categories);
    }

    public Task<ListGatewayResult<GroupValue>> ListPatronGroupsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Groups);
    }

    public Task<AddPatronGatewayResult> AddPatronAsync(NewPatron patron, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastNewPatron = patron;
        return Task.FromResult(Added);
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPaymentAmount = amount;
        return Task.FromResult(Payment);
    }

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Patron);
    }

    public Task<ListGatewayResult<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref ruleReads);
        return Task.FromResult(Rules);
    }

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        LastOrder = order;
        LastPage = page;
        return Task.FromResult(Search);
    }

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronAdvancedSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastAdvancedSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        LastOrder = order;
        LastPage = page;
        return Task.FromResult(Search);
    }

    public Task<StoredPatronGatewayResult> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Stored);
    }

    public Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        NewPatron patron,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastUpdate = (patronId, patron, libraryCode);
        return Task.FromResult(Updated);
    }

    public static PatronId Id(int value) =>
        PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
