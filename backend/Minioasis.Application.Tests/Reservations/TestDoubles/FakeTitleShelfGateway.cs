using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

/// <summary>
/// The two reads of a title's shelf (brief 023, rule 10). A title without an entry in <see cref="Copies"/> is one that
/// the library system does not hold, and a title without an entry in <see cref="Reservations"/> has no reservation.
/// Each read is recorded in <see cref="Calls"/>, and throws <see cref="Failure"/> when it is set. The read of the
/// reservations alone throws <see cref="ReservationsFailure"/> when it is set.
/// </summary>
internal sealed class FakeTitleShelfGateway : ITitleShelfGateway
{
    public Dictionary<int, TitleCopies> Copies { get; } = [];

    public Dictionary<int, IReadOnlyList<StoredReservation>> Reservations { get; } = [];

    public Exception? Failure
    {
        get; init;
    }

    public Exception? ReservationsFailure
    {
        get; init;
    }

    public List<string> Calls { get; } = [];

    public Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Record($"copies {titleId}");
        return Task.FromResult(Copies.GetValueOrDefault(titleId.Value));
    }

    public Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Record($"reservations {titleId}");
        if (ReservationsFailure is not null)
        {
            throw ReservationsFailure;
        }

        return Task.FromResult(Reservations.GetValueOrDefault(titleId.Value) ?? []);
    }

    private void Record(string call)
    {
        Calls.Add(call);
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
