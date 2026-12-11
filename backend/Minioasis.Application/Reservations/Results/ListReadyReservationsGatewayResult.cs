using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Reservations.Results;

/// <summary>
/// The gateway's answer to a read of the books ready for pickup: the number of all of them and those of the page when
/// they were read, otherwise the outcome.
/// </summary>
public sealed class ListReadyReservationsGatewayResult
{
    private ListReadyReservationsGatewayResult(ListOutcome outcome, int total, IReadOnlyList<ReadyReservation>? reservations)
    {
        Outcome = outcome;
        Total = total;
        Reservations = reservations;
    }

    public ListOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all books ready for pickup, which can be more than the books of the page.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<ReadyReservation>? Reservations
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Reservations))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static ListReadyReservationsGatewayResult Listed(int total, IReadOnlyList<ReadyReservation> reservations)
    {
        ArgumentNullException.ThrowIfNull(reservations);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, reservations.Count);
        return new ListReadyReservationsGatewayResult(ListOutcome.Listed, total, reservations);
    }

    public static ListReadyReservationsGatewayResult Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListReadyReservationsGatewayResult(outcome, 0, null);
    }
}
