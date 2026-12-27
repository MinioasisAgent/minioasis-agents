using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Api.Tests.Reservations.TestDoubles;

/// <summary>
/// Every gateway of the reservation capability, answering with what the test sets and counting the calls.
/// </summary>
internal sealed class FakeReservationGateways :
    IGetPatronGateway,
    IListPatronReservationsGateway,
    ITitleShelfGateway,
    IPlaceReservationGateway,
    ICancelReservationGateway,
    IListReadyReservationsGateway,
    IListReservationsToFetchGateway,
    ISetAsideCopyGateway
{
    private int calls;
    private int writes;

    public GetPatronResponse? Patron
    {
        get; set;
    } = new GetPatronResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2099-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    public IReadOnlyList<StoredReservation>? PatronReservations { get; set; } = [];

    public TitleCopies? Copies
    {
        get; set;
    } = new TitleCopies(
        "The Little Prince",
        [Copy(1010, checkedOut: true)]);

    public IReadOnlyList<StoredReservation> TitleReservations { get; set; } = [];

    public PlaceReservationGatewayResult Placed { get; set; } = PlaceReservationGatewayResult.Placed(Reservation(36, priority: 2));

    /// <summary>Whether the cancellation finds the reservation.</summary>
    public bool Cancelled { get; set; } = true;

    public ListedPage<ReadyReservation> Ready { get; set; } = new ListedPage<ReadyReservation>(0, []);

    /// <summary>Every current reservation, for the list to fetch from the shelf.</summary>
    public IReadOnlyList<ReservationWithPatron> AllReservations { get; set; } = [];

    /// <summary>The copy that the barcode of Set aside finds; <c>null</c> is a barcode that no copy has.</summary>
    public CopyOfTitle? FoundCopy
    {
        get; set;
    } = new CopyOfTitle(TitleId.TryCreate(977, out var title) ? title : throw new InvalidOperationException(), Copy(1012, checkedOut: false));

    public SetAsideCopyGatewayResult SetAside { get; set; } = SetAsideCopyGatewayResult.NotSetAside;

    /// <summary>The exception that every read of the title's shelf throws, if any.</summary>
    public Exception? ShelfFailure
    {
        get; set;
    }

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    /// <summary>The number of writes: reservations placed and cancelled, and copies set aside.</summary>
    public int Writes => writes;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public TitleId? LastTitleId
    {
        get; private set;
    }

    public ReservationId? LastReservationId
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public static StoredReservation Reservation(
        int id,
        int patronId = 42,
        string? status = null,
        int priority = 1,
        string? barcode = null,
        DateOnly? lastDay = null) =>
        new(
            ReservationId.TryCreate(id, out var reservationId) ? reservationId : throw new ArgumentOutOfRangeException(nameof(id)),
            PatronId.TryCreate(patronId, out var patron) ? patron : throw new ArgumentOutOfRangeException(nameof(patronId)),
            977,
            null,
            new DateOnly(2026, 12, 11),
            status,
            priority,
            null,
            barcode,
            lastDay,
            Suspended: false);

    public static TitleCopy Copy(int itemId, bool checkedOut) =>
        new(ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)), 0, 0, 0, checkedOut, $"MO-{itemId}");

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Patron);
    }

    public Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(PatronReservations);
    }

    public Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastTitleId = titleId;
        return ShelfFailure is null ? Task.FromResult(Copies) : Task.FromException<TitleCopies?>(ShelfFailure);
    }

    public Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastTitleId = titleId;
        return ShelfFailure is null
            ? Task.FromResult(TitleReservations)
            : Task.FromException<IReadOnlyList<StoredReservation>>(ShelfFailure);
    }

    public Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref writes);
        LastPatronId = patronId;
        LastTitleId = titleId;
        return Task.FromResult(Placed);
    }

    public Task<bool> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref writes);
        LastReservationId = reservationId;
        return Task.FromResult(Cancelled);
    }

    public Task<ListedPage<ReadyReservation>> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPage = page;
        return Task.FromResult(Ready);
    }

    public Task<IReadOnlyList<ReservationWithPatron>> ListReservationsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(AllReservations);
    }

    public Task<CopyOfTitle?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(FoundCopy);
    }

    public Task<SetAsideCopyGatewayResult> SetAsideAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref writes);
        return Task.FromResult(SetAside);
    }
}
