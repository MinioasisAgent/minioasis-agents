using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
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
/// Reserves a title for a patron (brief 023, part 3, rules 1 to 6).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). Three reads follow, each of which can end the request
/// before anything is written: the patron (rule 2; brief 030, rule 3, which also reads the deposit and the balance), the title's copies (rule 3), and the title's current reservations
/// (rule 4). Minioasis checks a copy on the shelf itself, because Koha's <c>POST /holds</c> ignores the rule
/// <c>onshelfholds</c> (decision 3). The gateway then makes the one write, which is never repeated (part 5; EX-010).
/// </remarks>
public sealed class PlaceReservationUseCase(
    IGetPatronGateway patrons,
    PatronStanding standing,
    IPlaceReservationGateway reservations) : IUseCase<PlaceReservationRequest, PatronReservationResponse>
{
    public async Task<ApplicationResult<PatronReservationResponse>> ExecuteAsync(
        PlaceReservationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.TitleId is null)
        {
            return Failure(ReservationErrorDefinitions.InvalidRequest);
        }

        if (!TitleId.TryCreate(request.TitleId, out var titleId))
        {
            return Failure(ReservationErrorDefinitions.InvalidIdentifier);
        }

        var patron = await patrons.GetPatronAsync(patronId, cancellationToken);
        if (!patron.IsFound)
        {
            return patron.Outcome switch
            {
                GetPatronOutcome.NotFound => Failure(PatronErrorDefinitions.NotFound, ReservationRules.PatronMetadata(patronId)),
                GetPatronOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
                GetPatronOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
                GetPatronOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
            };
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron.Patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, refusalMetadata);
        }

        if (patron.Patron.Expired)
        {
            return Failure(ReservationErrorDefinitions.PatronExpired);
        }

        var copies = await reservations.ListTitleCopiesAsync(titleId, cancellationToken);
        if (!copies.IsListed)
        {
            return copies.Outcome switch
            {
                ListTitleCopiesOutcome.TitleNotFound => Failure(ReservationErrorDefinitions.TitleNotFound),
                ListTitleCopiesOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
                ListTitleCopiesOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
                ListTitleCopiesOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {copies.Outcome}."),
            };
        }

        if (!copies.Copies.Any(ReservationRules.CanBeLent))
        {
            return Failure(ReservationErrorDefinitions.NoCopies);
        }

        var titleReservations = await reservations.ListTitleReservationsAsync(titleId, cancellationToken);
        if (!titleReservations.IsListed)
        {
            return Failure(ListRules.ErrorOf(titleReservations.Outcome));
        }

        if (copies.Copies.Any(copy => ReservationRules.IsOnShelf(copy, titleReservations.Entries)))
        {
            return Failure(ReservationErrorDefinitions.CopyOnShelf);
        }

        if (titleReservations.Entries.Any(reservation => reservation.PatronId == patronId))
        {
            return Failure(ReservationErrorDefinitions.AlreadyReserved);
        }

        var placed = await reservations.PlaceReservationAsync(patronId, titleId, cancellationToken);
        if (placed.IsPlaced)
        {
            return ApplicationResult<PatronReservationResponse>.Success(ReservationRules.ToResponse(placed.Reservation, copies.Title));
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
            PlaceReservationOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
            PlaceReservationOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
            PlaceReservationOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {placed.Outcome}."),
        };
    }

    private static ApplicationResult<PatronReservationResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, ReservationRules.NoMetadata);

    private static ApplicationResult<PatronReservationResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronReservationResponse>.Failure(new ApplicationError(definition, ReservationOperationNames.Place, metadata));
}
