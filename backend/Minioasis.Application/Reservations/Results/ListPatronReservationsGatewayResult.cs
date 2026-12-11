using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Reservations.Results;

/// <summary>
/// The gateway's answer to a read of a patron's reservations: every current reservation when they were read, otherwise
/// the outcome.
/// </summary>
public sealed class ListPatronReservationsGatewayResult
{
    private ListPatronReservationsGatewayResult(ListPatronReservationsOutcome outcome, IReadOnlyList<StoredReservation>? reservations)
    {
        Outcome = outcome;
        Reservations = reservations;
    }

    public ListPatronReservationsOutcome Outcome
    {
        get;
    }

    public IReadOnlyList<StoredReservation>? Reservations
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Reservations))]
    public bool IsListed => Outcome == ListPatronReservationsOutcome.Listed;

    public static ListPatronReservationsGatewayResult Listed(IReadOnlyList<StoredReservation> reservations)
    {
        ArgumentNullException.ThrowIfNull(reservations);
        return new ListPatronReservationsGatewayResult(ListPatronReservationsOutcome.Listed, reservations);
    }

    public static ListPatronReservationsGatewayResult Failed(ListPatronReservationsOutcome outcome)
    {
        if (outcome == ListPatronReservationsOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListPatronReservationsGatewayResult(outcome, null);
    }
}
