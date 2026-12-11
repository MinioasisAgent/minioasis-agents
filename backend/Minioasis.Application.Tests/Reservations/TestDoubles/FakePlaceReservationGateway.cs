using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakePlaceReservationGateway(
    ListTitleCopiesGatewayResult copies,
    ListGatewayResult<StoredReservation> titleReservations,
    PlaceReservationGatewayResult placed) : IPlaceReservationGateway
{
    private int copyReads;
    private int reservationReads;
    private int writes;

    public int CopyReads => copyReads;

    public int ReservationReads => reservationReads;

    public int Writes => writes;

    public TitleId? LastTitleId
    {
        get; private set;
    }

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<ListTitleCopiesGatewayResult> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref copyReads);
        LastTitleId = titleId;
        return Task.FromResult(copies);
    }

    public Task<ListGatewayResult<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref reservationReads);
        LastTitleId = titleId;
        return Task.FromResult(titleReservations);
    }

    public Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref writes);
        LastPatronId = patronId;
        LastTitleId = titleId;
        return Task.FromResult(placed);
    }
}
