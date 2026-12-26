using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeListReservationsToFetchGateway(params ReservationWithPatron[] reservations) : IListReservationsToFetchGateway
{
    private int calls;

    public int Calls => calls;

    public Task<IReadOnlyList<ReservationWithPatron>> ListReservationsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult<IReadOnlyList<ReservationWithPatron>>(reservations);
    }
}
