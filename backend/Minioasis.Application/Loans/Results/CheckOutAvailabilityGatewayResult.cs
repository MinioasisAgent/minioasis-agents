using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Reservations.Models;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to whether a patron may borrow a copy (brief 045, part 3, rules 2 to 4): the refusal of brief
/// 007, rule 4, for every reason other than a reservation for another patron; otherwise the reservation, with what the
/// loan needs despite it.
/// </summary>
public sealed class CheckOutAvailabilityGatewayResult
{
    private CheckOutAvailabilityGatewayResult(
        CheckOutAvailabilityOutcome outcome,
        CheckOutBookGatewayResult? refusal,
        string? confirmationToken,
        ReservationId? reservationId)
    {
        Outcome = outcome;
        Refusal = refusal;
        ConfirmationToken = confirmationToken;
        ReservationId = reservationId;
    }

    public CheckOutAvailabilityOutcome Outcome
    {
        get;
    }

    /// <summary>The refusal, for <see cref="CheckOutAvailabilityOutcome.Blocked"/>.</summary>
    public CheckOutBookGatewayResult? Refusal
    {
        get;
    }

    /// <summary>
    /// The library system's confirmation that the loan may go ahead despite the reservation, for
    /// <see cref="CheckOutAvailabilityOutcome.ReservedForAnother"/>. It is a credential, and is never logged (ER-008).
    /// </summary>
    public string? ConfirmationToken
    {
        get;
    }

    /// <summary>The reservation for which the copy is set aside, for <see cref="CheckOutAvailabilityOutcome.SetAsideForAnother"/>.</summary>
    public ReservationId? ReservationId
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Refusal))]
    public bool IsBlocked => Outcome == CheckOutAvailabilityOutcome.Blocked;

    [MemberNotNullWhen(true, nameof(ConfirmationToken))]
    public bool IsReservedForAnother => Outcome == CheckOutAvailabilityOutcome.ReservedForAnother;

    [MemberNotNullWhen(true, nameof(ReservationId))]
    public bool IsSetAsideForAnother => Outcome == CheckOutAvailabilityOutcome.SetAsideForAnother;

    public static CheckOutAvailabilityGatewayResult Available() => new(CheckOutAvailabilityOutcome.Available, null, null, null);

    /// <summary>A refusal of brief 007, rule 4: any outcome of <see cref="CheckOutBookGatewayResult"/> except a loan.</summary>
    public static CheckOutAvailabilityGatewayResult Blocked(CheckOutBookGatewayResult refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        if (refusal.IsCheckedOut)
        {
            throw new ArgumentException("A refusal cannot be a loan.", nameof(refusal));
        }

        return new CheckOutAvailabilityGatewayResult(CheckOutAvailabilityOutcome.Blocked, refusal, null, null);
    }

    public static CheckOutAvailabilityGatewayResult ReservedForAnother(string confirmationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(confirmationToken);
        return new CheckOutAvailabilityGatewayResult(CheckOutAvailabilityOutcome.ReservedForAnother, null, confirmationToken, null);
    }

    public static CheckOutAvailabilityGatewayResult SetAsideForAnother(ReservationId reservationId)
    {
        ArgumentNullException.ThrowIfNull(reservationId);
        return new CheckOutAvailabilityGatewayResult(CheckOutAvailabilityOutcome.SetAsideForAnother, null, null, reservationId);
    }
}
