using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// The Koha gateways that the bot's tested use cases need, answered from lists that a test fills. A search by card
/// number matches the card number exactly, as Koha does; a search by expiry date matches the date exactly. A renewal, a
/// reservation, and a title search answer as a test sets them, and record what they were asked.
/// </summary>
internal sealed class FakeKoha :
    IListPatronCategoriesGateway,
    ISearchPatronsGateway,
    IGetPatronGateway,
    IGetRenewalsAllowedGateway,
    IListPatronLoansGateway,
    IPatronAccountGateway,
    IListReadyReservationsGateway,
    IMembershipGateway,
    IFindItemByBarcodeGateway,
    IRenewLoanGateway,
    IPlaceReservationGateway,
    IListMaterialTypesGateway,
    ISearchCatalogueListGateway,
    ISearchTitlesGateway
{
    public List<FoundPatron> Patrons { get; } = [];

    public Dictionary<int, List<CurrentLoan>> Loans { get; } = [];

    public List<ReadyReservation> Ready { get; } = [];

    /// <summary>The titles that every title search finds.</summary>
    public List<FoundTitle> Titles { get; } = [];

    /// <summary>The answer to the renewal of each loan, by loan id; a loan not named here is renewed for 14 more days.</summary>
    public Dictionary<int, RenewLoanGatewayResult> Renewals { get; } = [];

    /// <summary>The loans whose renewal was asked for, in order.</summary>
    public List<int> RenewalsAsked { get; } = [];

    /// <summary>The answer to a reservation; <c>null</c> places it.</summary>
    public PlaceReservationGatewayResult? Placement
    {
        get; set;
    }

    /// <summary>The reservations that were asked for, in order.</summary>
    public List<(int PatronId, int TitleId)> PlacementsAsked { get; } = [];

    /// <summary>When true, every read answers that Koha cannot be reached.</summary>
    public bool Unavailable
    {
        get; set;
    }

    /// <summary>When set, the read of a patron throws it, as an unexpected failure would.</summary>
    public Exception? Throws
    {
        get; set;
    }

    public static FoundPatron Patron(int id, string cardNumber, string? mobile, string? expiryDate = null) =>
        new(id.ToString(System.Globalization.CultureInfo.InvariantCulture), cardNumber, "First", "Last", null, null, mobile, "ADULT", null, null, expiryDate, false, null);

    public static CurrentLoan Loan(int id, string title, DateTimeOffset dueAt)
    {
        LoanId.TryCreate(id, out var loanId);
        Application.Items.Models.ItemId.TryCreate(id, out var itemId);
        return new CurrentLoan(loanId!, itemId!, id, null, title, dueAt.AddDays(-14), dueAt, 0, null);
    }

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Unavailable ? ListGatewayResult<PatronCategory>.Failed(ListOutcome.Unavailable) : ListGatewayResult<PatronCategory>.Listed([]));

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronAdvancedSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        var expiry = search.ExpiryDate.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var found = Patrons
            .Where(patron => search.CardNumber is null || patron.CardNumber == search.CardNumber)
            .Where(patron => expiry is null || patron.ExpiryDate == expiry)
            .ToList();
        return Task.FromResult(SearchPatronsGatewayResult.Listed(
            found.Count,
            [.. found.Skip((page.Number - 1) * page.Size).Take(page.Size)]));
    }

    /// <summary>Any patron is found, with the card number and expiry date of <see cref="Patrons"/> when it lists the patron.</summary>
    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        if (Throws is not null)
        {
            throw Throws;
        }

        var listed = Patrons.FirstOrDefault(patron => patron.Id == patronId.ToString());
        return Task.FromResult(Unavailable
            ? GetPatronGatewayResult.Failed(GetPatronOutcome.Unavailable)
            : GetPatronGatewayResult.Found(new GetPatronResponse(
                patronId.ToString(), listed?.CardNumber, null, null, null, null, listed?.ExpiryDate, null, null, null, null, null, null, null, null, null, null, null, null, false)));
    }

    public Task<GetRenewalsAllowedGatewayResult> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken) =>
        Task.FromResult(GetRenewalsAllowedGatewayResult.Read(null));

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(Unavailable
            ? ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.Unavailable)
            : ListPatronLoansGatewayResult.Listed(Loans.GetValueOrDefault(patronId.Value) ?? []));

    public Task<ListReadyReservationsGatewayResult> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken) =>
        Task.FromResult(Unavailable
            ? ListReadyReservationsGatewayResult.Failed(ListOutcome.Unavailable)
            : ListReadyReservationsGatewayResult.Listed(Ready.Count, [.. Ready.Skip((page.Number - 1) * page.Size).Take(page.Size)]));

    public Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken)
    {
        RenewalsAsked.Add(loanId.Value);
        var loan = Loans.Values.SelectMany(loans => loans).First(loan => loan.LoanId == loanId);
        return Task.FromResult(Renewals.GetValueOrDefault(loanId.Value)
            ?? RenewLoanGatewayResult.Renewed(new RenewedLoan(loan.DueAt.AddDays(14), loan.Renewals + 1)));
    }

    /// <summary>Every title has one copy, which is checked out, so that it can be reserved.</summary>
    public Task<ListTitleCopiesGatewayResult> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Application.Items.Models.ItemId.TryCreate(1, out var itemId);
        return Task.FromResult(ListTitleCopiesGatewayResult.Listed("Title", [new TitleCopy(itemId!, 0, 0, 0, true)]));
    }

    public Task<ListGatewayResult<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken) =>
        Task.FromResult(ListGatewayResult<StoredReservation>.Listed([]));

    public Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        PlacementsAsked.Add((patronId.Value, titleId.Value));
        ReservationId.TryCreate(1, out var reservationId);
        return Task.FromResult(Placement ?? PlaceReservationGatewayResult.Placed(
            new StoredReservation(reservationId!, patronId, titleId.Value, "Title", new DateOnly(2026, 12, 17), null, 1, null, null, null)));
    }

    public Task<ListGatewayResult<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Unavailable ? ListGatewayResult<CatalogueValue>.Failed(ListOutcome.Unavailable) : ListGatewayResult<CatalogueValue>.Listed([]));

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken) =>
        Task.FromResult(ListGatewayResult<FoundTitle>.Listed([.. Titles.Skip((page.Number - 1) * page.Size).Take(page.Size)]));

    // The tests search by title or author only, and renew by item, so no publisher or catalogue list is searched and no
    // barcode is read.

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<SearchCatalogueListGatewayResult> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FindItemByBarcodeGatewayResult> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>Every patron's account is empty, for the patron's status that getPatron adds.</summary>
    public Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<PatronAccount>.Read(new PatronAccount(0, 0, 0, [])));

    // The loans of these tests have no price, so no loan can count as lost, and no fine is read. No patron has a booked
    // patron type, so no membership is read.

    public Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayResult<StoredMembership>> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayResult<ChargeId>> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayOutcome> BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayOutcome> UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayOutcome> RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<MembershipGatewayOutcome> RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
