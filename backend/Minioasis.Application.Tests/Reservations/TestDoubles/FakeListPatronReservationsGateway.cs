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

    /// <summary>When set, the read throws it, as a failure of Koha.</summary>
    public Exception? Failure
    {
        get; init;
    }

    public Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Failure is null ? Task.FromResult(result) : throw Failure;
    }
}
