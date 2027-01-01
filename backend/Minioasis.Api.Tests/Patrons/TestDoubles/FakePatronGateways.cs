using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The three gateways of add patron, and the read of the circulation rules that the list of patron types also makes
/// since brief 004, the search of brief 006, and the read and the change of brief 009, answering with what the test sets
/// and recording each call.
/// </summary>
internal sealed class FakePatronGateways
    : IListPatronCategoriesGateway, IAddPatronGateway, IGetPatronGateway, IListPatronTypeLimitsGateway,
    ISearchPatronsGateway, IUpdatePatronGateway
{
    private int calls;
    private int ruleReads;

    public IReadOnlyList<PatronCategory> Categories
    {
        get; set;
    } =
    [
        new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("FEE", "Paying patron", 30m, IsStaff: false, MembershipMonths: 12),
        new PatronCategory("DEP", "Patron with a deposit", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 50),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
    ];

    public AddPatronGatewayResult Added
    {
        get; set;
    } = AddPatronGatewayResult.Added(
        new AddedPatron(Id(42), "1043", "Mei Ling", "Tan"));

    /// <summary>The failure that the add throws instead of answering; <c>null</c> by default.</summary>
    public KohaFailedException? AddFailure
    {
        get; set;
    }

    public EnrolmentFeePayment Payment { get; set; } = EnrolmentFeePayment.Recorded;

    /// <summary>The patron that the read returns; <c>null</c> by default, a patron that Koha does not have.</summary>
    public GetPatronResponse? Patron
    {
        get; set;
    }

    /// <summary>The rules of the patron types, none by default (brief 004).</summary>
    public IReadOnlyList<PatronTypeRuleEntry> Rules { get; set; } = [];

    /// <summary>The answer to a search (brief 006), no patron by default.</summary>
    public ListedPage<FoundPatron> Search { get; set; } = new ListedPage<FoundPatron>(0, []);

    /// <summary>The failure that a search throws instead of answering; <c>null</c> by default.</summary>
    public KohaFailedException? SearchFailure
    {
        get; set;
    }

    /// <summary>The patron that the read before an edit finds (brief 009), a patron of the type M3 by default.</summary>
    public StoredPatron? Stored
    {
        get; set;
    } = new StoredPatron("M3", "MAIN", "2026-12-04", "2027-12-03", null, []);

    /// <summary>The outcome of the change of a patron (brief 009).</summary>
    public UpdatePatronOutcome Updated { get; set; } = UpdatePatronOutcome.Updated;

    /// <summary>The failure that the change throws instead of answering; <c>null</c> by default.</summary>
    public KohaFailedException? UpdateFailure
    {
        get; set;
    }

    /// <summary>The number, the fields, and the stored record of the last change.</summary>
    public (PatronId Id, PatronDetails Details, StoredPatron Stored)? LastUpdate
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

    public PatronMembership? LastMembership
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

    /// <summary>The charges that the last payment named (brief 060, rule 2).</summary>
    public IReadOnlyList<int>? LastPaidChargeIds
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

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Categories);
    }

    public Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        PaidFee paidFee,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastNewPatron = patron;
        LastMembership = membership;
        return AddFailure is null ? Task.FromResult(Added) : Task.FromException<AddPatronGatewayResult>(AddFailure);
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPaymentAmount = amount;
        LastPaidChargeIds = chargeIds;
        return Task.FromResult(Payment);
    }

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Patron);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref ruleReads);
        return Task.FromResult(Rules);
    }

    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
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
        return SearchFailure is null ? Task.FromResult(Search) : Task.FromException<ListedPage<FoundPatron>>(SearchFailure);
    }

    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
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
        return SearchFailure is null ? Task.FromResult(Search) : Task.FromException<ListedPage<FoundPatron>>(SearchFailure);
    }

    public Task<StoredPatron?> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Stored);
    }

    public Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        PatronDetails details,
        StoredPatron stored,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastUpdate = (patronId, details, stored);
        return UpdateFailure is null ? Task.FromResult(Updated) : Task.FromException<UpdatePatronOutcome>(UpdateFailure);
    }

    public static PatronId Id(int value) =>
        PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
