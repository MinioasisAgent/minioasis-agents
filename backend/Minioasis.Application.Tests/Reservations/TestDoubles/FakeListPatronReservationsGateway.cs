using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal sealed class FakeListPatronReservationsGateway(IReadOnlyList<StoredReservation>? result) : IListPatronReservationsGateway
{
    private int calls;

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(result);
    }
}
