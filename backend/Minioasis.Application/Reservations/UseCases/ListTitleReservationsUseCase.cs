using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Lists a title's current reservations of every patron, with the title's name, for the notices that the patrons'
/// Telegram bot sends after a staff action and at 07:00 (brief 038, steps 13 and 14; part 3, "Koha operations"). It
/// makes the two existing reads of <see cref="ITitleShelfGateway"/>: the copies, for the name, and the reservations.
/// Writes nothing.
/// </summary>
public sealed class ListTitleReservationsUseCase(ITitleShelfGateway shelf) : IUseCase<ListTitleReservationsRequest, TitleReservationsResponse>
{
    public async Task<ApplicationResult<TitleReservationsResponse>> ExecuteAsync(
        ListTitleReservationsRequest request,
        CancellationToken cancellationToken)
    {
        if (!TitleId.TryCreate(request.TitleId, out var titleId))
        {
            return Failure(ReservationErrorDefinitions.InvalidIdentifier);
        }

        var copies = await shelf.ListTitleCopiesAsync(titleId, cancellationToken);
        if (copies is null)
        {
            return Failure(ReservationErrorDefinitions.TitleNotFound);
        }

        var reservations = await shelf.ListTitleReservationsAsync(titleId, cancellationToken);
        return ApplicationResult<TitleReservationsResponse>.Success(new TitleReservationsResponse(
            copies.Title,
            [
                .. reservations.Select(reservation =>
                {
                    var shown = ReservationRules.ToResponse(reservation);
                    return new TitleReservationResponse(
                        shown.Id,
                        reservation.PatronId.ToString(),
                        shown.State,
                        shown.QueuePosition,
                        shown.LastDay,
                        reservation.Suspended);
                }),
            ]));
    }

    private static ApplicationResult<TitleReservationsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleReservationsResponse>.Failure(new ApplicationError(definition, ReservationRules.NoMetadata));
}
