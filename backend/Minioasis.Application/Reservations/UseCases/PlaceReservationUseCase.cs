using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Reserves a title for a patron (brief 023, part 3, rules 1 to 6), and says whether a copy of the title is on the
/// shelf (rule 10; part 2, step 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). Three reads follow, each of which can end the request
/// before anything is written: the patron (rule 2; brief 030, rule 3, which also reads the deposit and the balance), the
/// title's copies (rule 3), and the title's current reservations (rule 4). A copy on the shelf does not stop the
/// reservation (decision 3); the same reads tell whether there is one. The gateway then makes the one write, which is
/// never repeated (part 5; EX-010). The Telegram bot uses this use case too (brief 038, rule 4). A reservation that
/// staff placed is announced to the patron; one that the patron placed in the bot is not, because the bot's answer
/// already tells the patron (brief 038, step 13).
/// </remarks>
public sealed class PlaceReservationUseCase(
    IGetPatronGateway patrons,
    PatronStanding standing,
    ITitleShelfGateway shelf,
    IPlaceReservationGateway reservations,
    IPatronNoticeGateway notices) : IUseCase<PlaceReservationRequest, PlacedReservationResponse>
{
    public async Task<ApplicationResult<PlacedReservationResponse>> ExecuteAsync(
        PlaceReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.TitleId is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (!TitleId.TryCreate(request.TitleId, out var titleId))
        {
            return Failure(ReservationErrorDefinitions.InvalidIdentifier);
        }

        var patron = await patrons.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return Failure(PatronErrorDefinitions.NotFound, ReservationRules.PatronMetadata(patronId));
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, refusalMetadata);
        }

        if (patron.Expired)
        {
            return Failure(ReservationErrorDefinitions.PatronExpired);
        }

        var copies = await shelf.ListTitleCopiesAsync(titleId, cancellationToken);
        if (copies is null)
        {
            return Failure(ReservationErrorDefinitions.TitleNotFound);
        }

        if (!copies.Copies.Any(ReservationRules.CanBeLent))
        {
            return Failure(ReservationErrorDefinitions.NoCopies);
        }

        var titleReservations = await shelf.ListTitleReservationsAsync(titleId, cancellationToken);
        if (titleReservations.Any(reservation => reservation.PatronId == patronId))
        {
            return Failure(ReservationErrorDefinitions.AlreadyReserved);
        }

        var placed = await reservations.PlaceReservationAsync(patronId, titleId, cancellationToken);
        if (placed.IsPlaced)
        {
            var copyOnShelf = copies.Copies.Any(copy => ReservationRules.IsOnShelf(copy, titleReservations));
            var response = ReservationRules.ToResponse(placed.Reservation, copies.Title);
            if (!request.PlacedByPatron)
            {
                notices.Send([new PatronNotice.ReservationPlaced(
                    patronId,
                    patron.CardNumber,
                    response.Title,
                    response.State == ReservationStates.Queued ? response.QueuePosition : null)]);
            }

            return ApplicationResult<PlacedReservationResponse>.Success(PlacedReservationResponse.From(response, copyOnShelf));
        }

        return placed.Outcome switch
        {
            PlaceReservationOutcome.PatronExpired => Failure(ReservationErrorDefinitions.PatronExpired),
            PlaceReservationOutcome.LimitReached => Failure(ReservationErrorDefinitions.LimitReached),
            PlaceReservationOutcome.AlreadyReserved => Failure(ReservationErrorDefinitions.AlreadyReserved),
            PlaceReservationOutcome.PatronOwes => Failure(ReservationErrorDefinitions.PatronOwes),
            PlaceReservationOutcome.PatronBlocked => Failure(ReservationErrorDefinitions.PatronBlocked),
            PlaceReservationOutcome.Refused => Failure(
                ReservationErrorDefinitions.Refused,
                new Dictionary<string, string> { ["reason"] = placed.Reason! }),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {placed.Outcome}."),
        };
    }

    private static ApplicationResult<PlacedReservationResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, ReservationRules.NoMetadata);

    private static ApplicationResult<PlacedReservationResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PlacedReservationResponse>.Failure(new ApplicationError(definition, metadata));
}
