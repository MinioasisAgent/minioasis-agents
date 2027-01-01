using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// The Koha gateways that the bot's tested use cases need, answered from lists that a test fills. A search by card
/// number matches the card number exactly, as Koha does; a search by expiry date matches the date exactly. A renewal, a
/// reservation, and a title search answer as a test sets them, and record what they were asked. Where Koha fails, the
/// fake throws <see cref="KohaFailedException"/>, as the real gateways do.
/// </summary>
internal sealed class FakeKoha :
    IListPatronCategoriesGateway,
    ISearchPatronsGateway,
    IGetPatronGateway,
    IGetRenewalsAllowedGateway,
    IListPatronLoansGateway,
    IListPatronTypeLimitsGateway,
    IPatronAccountGateway,
    IListReadyReservationsGateway,
    IListPatronReservationsGateway,
    IMembershipGateway,
    IFindItemByBarcodeGateway,
    IRenewLoanGateway,
    ITitleShelfGateway,
    IPlaceReservationGateway,
    IListMaterialTypesGateway,
    ISearchCatalogueListGateway,
    ISearchTitlesGateway,
    IListReservedCopiesGateway
{
    public List<FoundPatron> Patrons { get; } = [];

    public Dictionary<int, List<CurrentLoan>> Loans { get; } = [];

    public List<ReadyReservation> Ready { get; } = [];

    /// <summary>The current reservations of each patron, by patron id; a patron not named here has none.</summary>
    public Dictionary<int, List<StoredReservation>> Reservations { get; } = [];

    /// <summary>The current reservations of each title, of every patron, by title id; a title not named here has none.</summary>
    public Dictionary<int, List<StoredReservation>> TitleReservations { get; } = [];

    /// <summary>When true, the read of a title's reservations fails because Koha cannot be reached.</summary>
    public bool TitleReservationsFail
    {
        get; set;
    }

    /// <summary>How often a title's reservations were read.</summary>
    public int TitleReservationReads
    {
        get; private set;
    }

    /// <summary>The titles that every title search finds.</summary>
    public List<FoundTitle> Titles { get; } = [];

    /// <summary>The answer to the renewal of each loan, by loan id; a loan not named here is renewed for 14 more days.</summary>
    public Dictionary<int, RenewLoanGatewayResult> Renewals { get; } = [];

    /// <summary>The loans whose renewal fails because Koha cannot be reached, by loan id.</summary>
    public HashSet<int> RenewalFailures { get; } = [];

    /// <summary>The loans whose renewal was asked for, in order.</summary>
    public List<int> RenewalsAsked { get; } = [];

    /// <summary>The answer to a reservation; <c>null</c> places it.</summary>
    public PlaceReservationGatewayResult? Placement
    {
        get; set;
    }

    /// <summary>Whether the one copy of every title is on the shelf rather than checked out.</summary>
    public bool CopyOnShelf
    {
        get; set;
    }

    /// <summary>When true, a reservation fails because Koha cannot be reached.</summary>
    public bool PlacementFails
    {
        get; set;
    }

    /// <summary>The reservations that were asked for, in order.</summary>
    public List<(int PatronId, int TitleId)> PlacementsAsked { get; } = [];

    /// <summary>When true, every read fails because Koha cannot be reached.</summary>
    public bool Unavailable
    {
        get; set;
    }

    /// <summary>When set, the read of a patron and the list of ready reservations throw it, as an unexpected failure would.</summary>
    public Exception? Throws
    {
        get; set;
    }

    /// <summary>When set, the renewal of a loan cancels it and throws, as when the caller cancels during a renewal.</summary>
    public CancellationTokenSource? CancelOnRenewal
    {
        get; set;
    }

    public static FoundPatron Patron(int id, string cardNumber, string? mobile, string? expiryDate = null) =>
        new(id.ToString(System.Globalization.CultureInfo.InvariantCulture), cardNumber, "First", "Last", null, null, mobile, "ADULT", null, null, expiryDate, false, null);

    public static CurrentLoan Loan(int id, string title, DateTimeOffset dueAt)
    {
        LoanId.TryCreate(id, out var loanId);
        ItemId.TryCreate(id, out var itemId);
        return new CurrentLoan(loanId!, itemId!, id, null, title, dueAt.AddDays(-14), dueAt, 0, null);
    }

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<PatronCategory>>([]);
    }

    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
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
        return Task.FromResult(new ListedPage<FoundPatron>(
            found.Count,
            [.. found.Skip((page.Number - 1) * page.Size).Take(page.Size)]));
    }

    /// <summary>Any patron is found, with the card number and expiry date of <see cref="Patrons"/> when it lists the patron.</summary>
    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        if (Throws is not null)
        {
            throw Throws;
        }

        ThrowIfUnavailable();
        var listed = Patrons.FirstOrDefault(patron => patron.Id == patronId.ToString());
        return Task.FromResult<GetPatronResponse?>(new GetPatronResponse(
            patronId.ToString(), listed?.CardNumber, null, null, null, null, listed?.ExpiryDate, null, null, null, null, null, null, null, null, null, null, null, null, false));
    }

    public Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken) =>
        Task.FromResult<int?>(null);

    public Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<CurrentLoan>?>(Loans.GetValueOrDefault(patronId.Value) ?? []);
    }

    /// <summary>No patron type holds rules of its own, so no type has a fine cap (brief 051, rule 4).</summary>
    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<PatronTypeRuleEntry>>([]);
    }

    public Task<ListedPage<ReadyReservation>> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        if (Throws is not null)
        {
            throw Throws;
        }

        return Task.FromResult(new ListedPage<ReadyReservation>(Ready.Count, [.. Ready.Skip((page.Number - 1) * page.Size).Take(page.Size)]));
    }

    public Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<StoredReservation>?>(Reservations.GetValueOrDefault(patronId.Value) ?? []);
    }

    public Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken)
    {
        RenewalsAsked.Add(loanId.Value);
        if (CancelOnRenewal is { } cancellation)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (RenewalFailures.Contains(loanId.Value))
        {
            throw KohaUnavailable();
        }

        var loan = Loans.Values.SelectMany(loans => loans).First(loan => loan.LoanId == loanId);
        return Task.FromResult(Renewals.GetValueOrDefault(loanId.Value)
            ?? RenewLoanGatewayResult.Renewed(new RenewedLoan(loan.DueAt.AddDays(14), loan.Renewals + 1)));
    }

    /// <summary>Every title has one copy, which is checked out unless <see cref="CopyOnShelf"/> is set.</summary>
    public Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ItemId.TryCreate(1, out var itemId);
        return Task.FromResult<TitleCopies?>(new TitleCopies("Title", [new TitleCopy(itemId!, 0, 0, 0, !CopyOnShelf, "MO-1")]));
    }

    public Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        TitleReservationReads++;
        if (TitleReservationsFail)
        {
            throw KohaUnavailable();
        }

        return Task.FromResult<IReadOnlyList<StoredReservation>>(TitleReservations.GetValueOrDefault(titleId.Value) ?? []);
    }

    public Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        PlacementsAsked.Add((patronId.Value, titleId.Value));
        if (PlacementFails)
        {
            throw KohaUnavailable();
        }

        ReservationId.TryCreate(1, out var reservationId);
        return Task.FromResult(Placement ?? PlaceReservationGatewayResult.Placed(
            new StoredReservation(reservationId!, patronId, titleId.Value, "Title", new DateOnly(2026, 12, 17), null, 1, null, null, null, Suspended: false)));
    }

    public Task<IReadOnlyList<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<CatalogueValue>>([]);
    }

    public Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<FoundTitle>>([.. Titles.Skip((page.Number - 1) * page.Size).Take(page.Size)]);
    }

    /// <summary>The bot does not show how many copies are on the shelf, so its search must not read the reservations.</summary>
    public Task<IReadOnlySet<int>> ListReservedCopiesAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    // The tests search by title or author only, and renew by item, so no publisher or catalogue list is searched and no
    // barcode is read.

    public Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ItemId?> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>Every patron's account is empty, for the patron's status that getPatron adds.</summary>
    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(new PatronAccount(0, 0, 0, []));

    // The loans of these tests have no price, so no loan can count as lost, and no fine is read. No patron has a booked
    // patron type, so no membership is read.

    public Task<ListedPage<AccountCharge>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<AccountCredit?> ReadCreditAsync(PatronId patronId, ChargeId creditId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task CreditChargeAsync(PatronId patronId, string creditType, decimal amount, int chargeId, string note, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<int> AddChargeAsync(
        PatronId patronId,
        string debitType,
        decimal amount,
        string? note,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task TakeFromDepositAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, string reason, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<StoredMembership?> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task AddPaidFeeAsync(PatronId patronId, PaidFee paidFee, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    private static KohaFailedException KohaUnavailable() =>
        new(KohaErrorDefinitions.Unavailable, "Koha cannot be reached.");

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw KohaUnavailable();
        }
    }
}
