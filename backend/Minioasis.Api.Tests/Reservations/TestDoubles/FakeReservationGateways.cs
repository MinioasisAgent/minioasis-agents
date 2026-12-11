using Minioasis.Application.Items.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Api.Tests.Reservations.TestDoubles;

/// <summary>
/// Every gateway of the reservation capability, answering with what the test sets and counting the calls.
/// </summary>
internal sealed class FakeReservationGateways :
    IGetPatronGateway,
    IListPatronReservationsGateway,
    IPlaceReservationGateway,
    ICancelReservationGateway,
    IListReadyReservationsGateway
{
    private int calls;
    private int writes;

    public GetPatronGatewayResult Patron
    {
        get; set;
    } = GetPatronGatewayResult.Found(new GetPatronResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2099-12-04", "M3", "FAMILY", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false));

    public ListPatronReservationsGatewayResult PatronReservations { get; set; } = ListPatronReservationsGatewayResult.Listed([]);

    public ListTitleCopiesGatewayResult Copies
    {
        get; set;
    } = ListTitleCopiesGatewayResult.Listed(
        "The Little Prince",
        [new TitleCopy(ItemId.TryCreate(1010, out var item) ? item : throw new InvalidOperationException(), 0, 0, 0, CheckedOut: true)]);

    public ListGatewayResult<StoredReservation> TitleReservations { get; set; } = ListGatewayResult<StoredReservation>.Listed([]);

    public PlaceReservationGatewayResult Placed { get; set; } = PlaceReservationGatewayResult.Placed(Reservation(36, priority: 2));

    public CancelReservationOutcome Cancelled { get; set; } = CancelReservationOutcome.Cancelled;

    public ListReadyReservationsGatewayResult Ready { get; set; } = ListReadyReservationsGatewayResult.Listed(0, []);

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    /// <summary>The number of writes: reservations placed and cancelled.</summary>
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
            lastDay);

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Patron);
    }

    public Task<ListPatronReservationsGatewayResult> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(PatronReservations);
    }

    public Task<ListTitleCopiesGatewayResult> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastTitleId = titleId;
        return Task.FromResult(Copies);
    }

    public Task<ListGatewayResult<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastTitleId = titleId;
        return Task.FromResult(TitleReservations);
    }

    public Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref writes);
        LastPatronId = patronId;
        LastTitleId = titleId;
        return Task.FromResult(Placed);
    }

    public Task<CancelReservationOutcome> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Interlocked.Increment(ref writes);
        LastReservationId = reservationId;
        return Task.FromResult(Cancelled);
    }

    public Task<ListReadyReservationsGatewayResult> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPage = page;
        return Task.FromResult(Ready);
    }
}
