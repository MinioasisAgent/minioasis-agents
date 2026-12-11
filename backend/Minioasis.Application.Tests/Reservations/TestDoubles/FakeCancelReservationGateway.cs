using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeCancelReservationGateway(CancelReservationOutcome outcome) : ICancelReservationGateway
{
    private int calls;

    public int Calls => calls;

    public ReservationId? LastReservationId
    {
        get; private set;
    }

    public Task<CancelReservationOutcome> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastReservationId = reservationId;
        return Task.FromResult(outcome);
    }
}
