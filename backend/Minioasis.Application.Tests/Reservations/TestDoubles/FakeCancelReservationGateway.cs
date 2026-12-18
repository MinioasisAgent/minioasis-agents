using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeCancelReservationGateway(bool found = true) : ICancelReservationGateway
{
    private int calls;

    public int Calls => calls;

    public ReservationId? LastReservationId
    {
        get; private set;
    }

    public Task<bool> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastReservationId = reservationId;
        return Task.FromResult(found);
    }
}
