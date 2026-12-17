using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeListReadyReservationsGateway(ListedPage<ReadyReservation> result) : IListReadyReservationsGateway
{
    private int calls;

    public int Calls => calls;

    public ListPage? LastPage
    {
        get; private set;
    }

    public Task<ListedPage<ReadyReservation>> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPage = page;
        return Task.FromResult(result);
    }
}
