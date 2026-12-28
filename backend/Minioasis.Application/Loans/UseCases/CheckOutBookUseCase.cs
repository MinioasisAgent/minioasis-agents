using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Checks out a book to a patron by the book's barcode (brief 007, part 3), and, when staff ask for it, despite a
/// reservation for another patron (brief 045, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The patron is read first, because Koha's availability
/// request answers 500 for a patron that does not exist (rule 2). A terminated patron, and a patron who owes at least
/// the deposit, are refused before anything is written (brief 030, rule 3). Without "check out anyway", the gateway then
/// makes the one write (brief 045, rule 1); a copy refused only for a reservation is still checked out when enough
/// spare copies stay on the shelf (brief 045, rule 6). No write is ever repeated (part 5; EX-010).
/// <para>
/// Before the check-out, the patron's own reservations are read, because Koha fills the patron's reservation of the
/// title at the check-out and moves the queue without saying so (brief 038, part 3). After the loan, the patron is told,
/// and so are the patrons whose reservation or place in the queue the check-out changed (step 13; rule 7). If the
/// reservations cannot be read, the check-out goes ahead and only the check-out notice is sent.
/// </para>
/// </remarks>
public sealed class CheckOutBookUseCase(
    IGetPatronGateway patronGateway,
    PatronStanding standing,
    ICheckOutBookGateway checkOutGateway,
    ICheckOutAnywayGateway anywayGateway,
    ITitleShelfGateway shelf,
    IListPatronReservationsGateway patronReservations,
    IPatronNoticeGateway notices,
    LostBookCharge lostCharge,
    TimeProvider timeProvider) : IUseCase<CheckOutBookRequest, LoanResponse>
{
    private const string ReasonSeparator = ", ";

    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<LoanResponse>> ExecuteAsync(CheckOutBookRequest request, CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.Barcode is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(LoanErrorDefinitions.InvalidBarcode);
        }

        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, refusalMetadata);
        }

        var ownReservations = await ReadOwnReservationsAsync(patronId, cancellationToken);
        var (result, putBack) = request.CheckOutAnyway
            ? await CheckOutAnywayAsync(patronId, barcode, cancellationToken)
            : (await checkOutGateway.CheckOutBookAsync(patronId, barcode, cancellationToken), null);
        if (!request.CheckOutAnyway && result.Outcome == CheckOutBookOutcome.Reserved)
        {
            result = await CheckOutSpareCopyAsync(patronId, barcode, cancellationToken);
        }
        if (result.IsCheckedOut)
        {
            // A new loan is not late, so its copy does not count as lost (brief 051, rule 4).
            var loan = LoanRules.ToResponse(result.Loan, timeProvider.GetUtcNow(), lost: false, lostCharge);
            notices.Send(Notices(patronId, patron.CardNumber, result.Loan, loan.DueDate, ownReservations, putBack));
            return ApplicationResult<LoanResponse>.Success(loan);
        }

        return result.Outcome switch
        {
            CheckOutBookOutcome.ItemNotFound => Failure(LoanErrorDefinitions.ItemNotFound, new Dictionary<string, string> { ["barcode"] = barcode.Value }),
            CheckOutBookOutcome.AlreadyOnLoan => Failure(LoanErrorDefinitions.AlreadyOnLoan),
            CheckOutBookOutcome.PatronExpired => Failure(LoanErrorDefinitions.PatronExpired),
            CheckOutBookOutcome.PatronBlocked => Failure(LoanErrorDefinitions.PatronBlocked),
            CheckOutBookOutcome.PatronOwes => Failure(LoanErrorDefinitions.PatronOwes),
            CheckOutBookOutcome.TooMany => Failure(LoanErrorDefinitions.TooMany),
            CheckOutBookOutcome.OnLoanToAnother => Failure(LoanErrorDefinitions.OnLoanToAnother),
            CheckOutBookOutcome.Reserved => Failure(LoanErrorDefinitions.Reserved),
            CheckOutBookOutcome.NotForLoan => Failure(LoanErrorDefinitions.NotForLoan),
            CheckOutBookOutcome.Refused => Failure(LoanErrorDefinitions.Refused, Reasons(result.Reasons)),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    /// <summary>
    /// Checks the copy out despite a reservation for another patron (brief 045, part 3). Every other reason refuses the
    /// loan before anything is written (rule 2). A copy set aside for the other patron is first put back in the queue,
    /// one time only, and the availability is read again, also when the reservation no longer exists (rules 3 and 5).
    /// If the copy is still set aside, the loan is refused as reserved. A reservation in the queue is overridden with
    /// the confirmation of the last availability answer (rule 4). Also returns the reservation that was put back, or
    /// <c>null</c> when none was.
    /// </summary>
    private async Task<(CheckOutBookGatewayResult Result, ReservationId? PutBack)> CheckOutAnywayAsync(
        PatronId patronId,
        Barcode barcode,
        CancellationToken cancellationToken)
    {
        var copy = await anywayGateway.FindCopyAsync(barcode, cancellationToken);
        if (copy is null)
        {
            return (CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.ItemNotFound), null);
        }

        ReservationId? putBack = null;
        var availability = await anywayGateway.CheckAvailabilityAsync(patronId, copy, cancellationToken);
        if (availability.IsSetAsideForAnother)
        {
            // Whether Koha still had the reservation or not, the availability is read again (rules 3 and 5).
            if (await anywayGateway.PutReservationFirstInQueueAsync(availability.ReservationId, cancellationToken))
            {
                putBack = availability.ReservationId;
            }

            availability = await anywayGateway.CheckAvailabilityAsync(patronId, copy, cancellationToken);
        }

        if (availability.IsBlocked)
        {
            return (availability.Refusal, putBack);
        }

        var result = availability.Outcome switch
        {
            CheckOutAvailabilityOutcome.Available => await anywayGateway.CheckOutAsync(patronId, copy, confirmationToken: null, cancellationToken),
            CheckOutAvailabilityOutcome.ReservedForAnother =>
                await anywayGateway.CheckOutAsync(patronId, copy, availability.ConfirmationToken, cancellationToken),
            CheckOutAvailabilityOutcome.SetAsideForAnother => CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved),
            _ => throw new InvalidOperationException($"The gateway returned the unknown availability {availability.Outcome}."),
        };
        return (result, putBack);
    }

    /// <summary>
    /// The patron's current reservations before the check-out, or <c>null</c> when they cannot be read. A failure of
    /// Koha here does not stop the check-out; it only leaves out the notices that need the reservations (brief 038, part
    /// 3).
    /// </summary>
    private async Task<IReadOnlyList<StoredReservation>?> ReadOwnReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        try
        {
            return await patronReservations.ListPatronReservationsAsync(patronId, cancellationToken);
        }
        catch (KohaFailedException)
        {
            return null;
        }
    }

    /// <summary>
    /// The notices of a check-out (brief 038, step 13; rule 7). Koha fills the patron's own reservation of the title
    /// that waits in the queue, so every reservation behind it moves up one place. "Check out anyway" first puts another
    /// patron's ready reservation back as number 1, so that patron's book is no longer ready, and every reservation from
    /// place 2 has moved down one place; with the patron's own reservation filled after it, only the reservations ahead
    /// of the patron's old place have moved. Without the patron's reservations, only the check-out notice is sent.
    /// </summary>
    private static List<PatronNotice> Notices(
        PatronId patronId,
        string? cardNumber,
        CurrentLoan loan,
        DateOnly dueDate,
        IReadOnlyList<StoredReservation>? ownReservations,
        ReservationId? putBack)
    {
        List<PatronNotice> notices = [new PatronNotice.CheckedOut(patronId, cardNumber, loan.Title, dueDate)];
        if (ownReservations is null || loan.BibliographicRecordId is not { } titleNumber || !TitleId.TryCreate(titleNumber, out var titleId))
        {
            return notices;
        }

        var ownPlace = ownReservations
            .FirstOrDefault(reservation => reservation.TitleId == titleNumber && reservation.Status is null)
            ?.Priority;
        if (putBack is not null)
        {
            notices.Add(new PatronNotice.NoLongerReady(putBack, titleId, loan.Title));
            notices.Add(new PatronNotice.QueueMoved(titleId, loan.Title, FromPlace: 2, ToPlace: ownPlace));
        }
        else if (ownPlace is { } place)
        {
            notices.Add(new PatronNotice.QueueMoved(titleId, loan.Title, FromPlace: place, ToPlace: null));
        }

        return notices;
    }

    /// <summary>
    /// Checks out a copy that Koha refused only because of a reservation in the queue, when enough other copies of the
    /// title stay on the shelf for the other patrons who wait (brief 045, rule 6). The availability is read again,
    /// because the refusal of brief 007 does not say whether the reservation was the only reason. The copy is checked
    /// out with the confirmation of that answer when the copies on the shelf other than this one are at least as many as
    /// the other patrons' reservations in the queue, and no reservation in the queue names this copy. Otherwise, and when
    /// Koha's answer has any other reason, the loan is refused as reserved, and staff can use "check out anyway".
    /// </summary>
    private async Task<CheckOutBookGatewayResult> CheckOutSpareCopyAsync(
        PatronId patronId,
        Barcode barcode,
        CancellationToken cancellationToken)
    {
        var reserved = CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved);
        var copy = await anywayGateway.FindCopyAsync(barcode, cancellationToken);
        if (copy?.BibliographicRecordId is not { } titleNumber || !TitleId.TryCreate(titleNumber, out var titleId))
        {
            return reserved;
        }

        var availability = await anywayGateway.CheckAvailabilityAsync(patronId, copy, cancellationToken);
        if (!availability.IsReservedForAnother
            || await shelf.ListTitleCopiesAsync(titleId, cancellationToken) is not { } copies)
        {
            return reserved;
        }

        var reservations = await shelf.ListTitleReservationsAsync(titleId, cancellationToken);
        var queued = reservations.Where(ReservationRules.IsQueued).ToList();
        if (queued.Any(reservation => reservation.ItemId == copy.ItemId.Value))
        {
            return reserved;
        }

        var waiting = queued.Count(reservation => reservation.PatronId != patronId);
        var spare = copies.Copies.Count(other => other.ItemId != copy.ItemId && ReservationRules.IsOnShelf(other, reservations));
        return spare >= waiting
            ? await anywayGateway.CheckOutAsync(patronId, copy, availability.ConfirmationToken, cancellationToken)
            : reserved;
    }

    /// <summary>
    /// Koha's codes, joined by ", ", as the value of <c>{reasons}</c> (rules 4 and 6). When Koha named none, the value
    /// is left out, so that the message's default text, "no reason given", fills the placeholder.
    /// </summary>
    private static IReadOnlyDictionary<string, string> Reasons(IReadOnlyList<string> reasons) =>
        reasons.Count == 0
            ? NoMetadata
            : new Dictionary<string, string> { ["reasons"] = string.Join(ReasonSeparator, reasons) };

    private static ApplicationResult<LoanResponse> Failure(ApplicationErrorDefinition definition) => Failure(definition, NoMetadata);

    private static ApplicationResult<LoanResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanResponse>.Failure(new ApplicationError(definition, metadata));
}
