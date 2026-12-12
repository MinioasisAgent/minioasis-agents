using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Reservations.Results;

/// <summary>
/// The gateway's answer to a reservation: the new reservation when it was placed, otherwise the outcome. A refusal for
/// another reason (<see cref="PlaceReservationOutcome.Refused"/>) also carries the library system's code or status.
/// </summary>
public sealed class PlaceReservationGatewayResult
{
    private PlaceReservationGatewayResult(PlaceReservationOutcome outcome, StoredReservation? reservation, string? reason)
    {
        Outcome = outcome;
        Reservation = reservation;
        Reason = reason;
    }

    public PlaceReservationOutcome Outcome
    {
        get;
    }

    public StoredReservation? Reservation
    {
        get;
    }

    /// <summary>The library system's code or status, for <see cref="PlaceReservationOutcome.Refused"/> only.</summary>
    public string? Reason
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Reservation))]
    public bool IsPlaced => Outcome == PlaceReservationOutcome.Placed;

    public static PlaceReservationGatewayResult Placed(StoredReservation reservation)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        return new PlaceReservationGatewayResult(PlaceReservationOutcome.Placed, reservation, null);
    }

    /// <summary>A refusal for a reason that no other outcome names, with the library system's code or status.</summary>
    public static PlaceReservationGatewayResult Refused(string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(reason);
        return new PlaceReservationGatewayResult(PlaceReservationOutcome.Refused, null, reason);
    }

    public static PlaceReservationGatewayResult Failed(PlaceReservationOutcome outcome)
    {
        if (outcome is PlaceReservationOutcome.Placed or PlaceReservationOutcome.Refused || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome other than Refused.");
        }

        return new PlaceReservationGatewayResult(outcome, null, null);
    }
}
