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
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// The Koha gateways that the bot's tested use cases need, answered from lists that a test fills. A search by card
/// number matches the card number exactly, as Koha does; a search by expiry date matches the date exactly.
/// </summary>
internal sealed class FakeKoha :
    IListPatronCategoriesGateway,
    ISearchPatronsGateway,
    IGetPatronGateway,
    IGetRenewalsAllowedGateway,
    IListPatronLoansGateway,
    IPatronAccountGateway,
    IListReadyReservationsGateway,
    IMembershipGateway
{
    public List<FoundPatron> Patrons { get; } = [];

    public Dictionary<int, List<CurrentLoan>> Loans { get; } = [];

    public List<ReadyReservation> Ready { get; } = [];

    /// <summary>When true, every read answers that Koha cannot be reached.</summary>
    public bool Unavailable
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

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(Unavailable
            ? GetPatronGatewayResult.Failed(GetPatronOutcome.Unavailable)
            : GetPatronGatewayResult.Found(new GetPatronResponse(
                patronId.ToString(), null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, false)));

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
