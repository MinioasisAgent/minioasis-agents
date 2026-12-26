using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Titles.Models;
using System.Globalization;

namespace Minioasis.Api.Tests.Loans.TestDoubles;

/// <summary>
/// The seven gateways of the loan capability: the read of the patron, the loan, the loan despite a reservation (brief
/// 045), the reads of the title's shelf for a spare copy (brief 045, rule 6), the list of loans, the read of the
/// renewals that the patron's type allows, and the read of the patron types' rules for their fine caps (brief 051, rule
/// 4), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeLoanGateways
    : IGetPatronGateway,
    ICheckOutBookGateway,
    ICheckOutAnywayGateway,
    ITitleShelfGateway,
    IListPatronLoansGateway,
    IGetRenewalsAllowedGateway,
    IListPatronTypeLimitsGateway
{
    private int calls;

    /// <summary>The patron that the read returns; <c>null</c> is a patron that Koha does not have.</summary>
    public GetPatronResponse? Patron
    {
        get; set;
    } = new GetPatronResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    public CheckOutBookGatewayResult CheckOut
    {
        get; set;
    } = CheckOutBookGatewayResult.CheckedOut(
        Loan(232, "2026-12-09T00:21:46+08:00", "2099-12-23T23:59:00+08:00"));

    /// <summary>
    /// The answers to the availability requests of "check out anyway" and of a spare copy, one after the other. Once the
    /// queue is empty, the answer is a copy set aside for another patron, which no rule checks out without "check out
    /// anyway".
    /// </summary>
    public Queue<CheckOutAvailabilityGatewayResult> Availabilities { get; } = [];

    /// <summary>The answer to the write with a confirmation; <c>null</c> answers with <see cref="CheckOut"/>.</summary>
    public CheckOutBookGatewayResult? ConfirmedCheckOut
    {
        get; set;
    }

    /// <summary>The copies of the copy's title, for a spare copy (brief 045, rule 6); <c>null</c> is a title that Koha does not have.</summary>
    public TitleCopies? ShelfCopies
    {
        get; set;
    }

    /// <summary>The current reservations of the copy's title, for a spare copy (brief 045, rule 6).</summary>
    public IReadOnlyList<StoredReservation> ShelfReservations { get; set; } = [];

    /// <summary>The exception that the second write of "check out anyway" throws, if any.</summary>
    public Exception? AnywayCheckOutFailure
    {
        get; set;
    }

    /// <summary>The calls to the gateway of "check out anyway", in order, as short texts.</summary>
    public List<string> AnywayCalls { get; } = [];

    /// <summary>The patron's loans; <c>null</c> is a patron that Koha does not have.</summary>
    public IReadOnlyList<CurrentLoan>? Loans { get; set; } = [];

    /// <summary>The renewals that the patron's type allows; <c>null</c> is a type without a rule.</summary>
    public int? RenewalsAllowed { get; set; } = 2;

    /// <summary>The rules of the patron types, for their fine caps.</summary>
    public IReadOnlyList<PatronTypeRuleEntry> Rules { get; set; } = [];

    public string? LastPatronTypeCode
    {
        get; private set;
    }

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    /// <summary>A loan of the item, whose title has the number <paramref name="itemId"/> + 1 and whose loan has the number <paramref name="itemId"/> + 5000.</summary>
    public static CurrentLoan Loan(
        int itemId,
        string checkedOutAt,
        string dueAt,
        string? barcode = "MO-0001",
        string? title = "The Little Prince",
        int renewals = 0,
        decimal? price = null) =>
        new(
            LoanId.TryCreate(itemId + 5000, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(itemId)),
            ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)),
            itemId + 1,
            barcode,
            title,
            DateTimeOffset.Parse(checkedOutAt, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture),
            renewals,
            price);

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record(patronId);
        return Task.FromResult(Patron);
    }

    public Task<CheckOutBookGatewayResult> CheckOutBookAsync(PatronId patronId, Barcode barcode, CancellationToken cancellationToken)
    {
        Record(patronId);
        LastBarcode = barcode;
        return Task.FromResult(CheckOut);
    }

    public Task<LoanCopy?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        AnywayCalls.Add($"find {barcode.Value}");
        return Task.FromResult<LoanCopy?>(CheckOut.Loan is { } loan
            ? new LoanCopy(loan.ItemId, loan.BibliographicRecordId, barcode.Value, loan.Title, loan.Price)
            : new LoanCopy(ItemId.TryCreate(232, out var itemId) ? itemId : throw new InvalidOperationException(), 233, barcode.Value, "The Little Prince", null));
    }

    public Task<CheckOutAvailabilityGatewayResult> CheckAvailabilityAsync(PatronId patronId, LoanCopy copy, CancellationToken cancellationToken)
    {
        Record(patronId);
        AnywayCalls.Add($"availability {patronId} {copy.ItemId}");
        return Task.FromResult(Availabilities.TryDequeue(out var availability)
            ? availability
            : CheckOutAvailabilityGatewayResult.SetAsideForAnother(ReservationId.TryCreate(1, out var reservationId) ? reservationId : throw new InvalidOperationException()));
    }

    public Task<bool> PutReservationFirstInQueueAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        AnywayCalls.Add($"put back {reservationId}");
        return Task.FromResult(true);
    }

    public Task<CheckOutBookGatewayResult> CheckOutAsync(PatronId patronId, LoanCopy copy, string? confirmationToken, CancellationToken cancellationToken)
    {
        Record(patronId);
        AnywayCalls.Add($"check out {patronId} {copy.ItemId} {confirmationToken ?? "without a token"}");
        return AnywayCheckOutFailure is null
            ? Task.FromResult(ConfirmedCheckOut ?? CheckOut)
            : Task.FromException<CheckOutBookGatewayResult>(AnywayCheckOutFailure);
    }

    public Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        AnywayCalls.Add($"copies {titleId}");
        return Task.FromResult(ShelfCopies);
    }

    public Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        AnywayCalls.Add($"reservations {titleId}");
        return Task.FromResult(ShelfReservations);
    }

    public Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record(patronId);
        return Task.FromResult(Loans);
    }

    public Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronTypeCode = patronTypeCode;
        return Task.FromResult(RenewalsAllowed);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Rules);
    }

    private void Record(PatronId patronId)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
    }
}
