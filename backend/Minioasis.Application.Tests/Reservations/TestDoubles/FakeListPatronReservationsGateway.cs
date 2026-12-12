using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Results;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult result) : IListPatronReservationsGateway
{
    private int calls;

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<ListPatronReservationsGatewayResult> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(result);
    }
}
