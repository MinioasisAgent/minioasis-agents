using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;
using System.Globalization;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Lists one page of the reserved titles that have a copy on the shelf, so that staff fetch those copies (brief 023,
/// part 2, step 11; part 3, rules 1 and 10). When a read of Koha fails, nothing is returned in part.
/// </summary>
/// <remarks>
/// Koha cannot say in one request whether a title has a copy on the shelf, so every current reservation is read in one
/// request, and the copies of each title with a reservation in the queue are read once. The rows are ordered and paged
/// here, not in Koha (decision 10).
/// </remarks>
public sealed class ListReservationsToFetchUseCase(
    IListReservationsToFetchGateway reservations,
    ITitleShelfGateway shelf) : IUseCase<ListReservationsToFetchRequest, ReservationsToFetchResponse>
{
    public async Task<ApplicationResult<ReservationsToFetchResponse>> ExecuteAsync(
        ListReservationsToFetchRequest request,
        CancellationToken cancellationToken)
    {
        if (!ListPage.TryParse(request.Page, request.PageSize, out var page))
        {
            return ApplicationResult<ReservationsToFetchResponse>.Failure(
                new ApplicationError(ReservationErrorDefinitions.InvalidPage, ReservationRules.NoMetadata));
        }

        var all = await reservations.ListReservationsAsync(cancellationToken);
        var queuedByTitle = all
            .Where(entry => entry.Reservation.TitleId is not null && ReservationRules.IsQueued(entry.Reservation))
            .GroupBy(entry => entry.Reservation.TitleId!.Value);

        var rows = new List<ReservationToFetchResponse>();
        foreach (var queue in queuedByTitle)
        {
            if (!TitleId.TryCreate(queue.Key, out var titleId)
                || await shelf.ListTitleCopiesAsync(titleId, cancellationToken) is not { } copies)
            {
                // A title that Koha no longer holds gives no row.
                continue;
            }

            // Every reservation of the title counts, also one that is ready for pickup, because it names its copy.
            var titleReservations = all
                .Select(entry => entry.Reservation)
                .Where(reservation => reservation.TitleId == queue.Key)
                .ToList();
            var barcodes = copies.Copies
                .Where(copy => ReservationRules.IsOnShelf(copy, titleReservations))
                .Select(copy => copy.Barcode)
                .OfType<string>()
                .ToList();
            if (barcodes.Count == 0)
            {
                continue;
            }

            var first = queue
                .OrderBy(entry => entry.Reservation.Priority)
                .ThenBy(entry => entry.Reservation.Id.Value)
                .First();
            rows.Add(new ReservationToFetchResponse(
                queue.Key.ToString(CultureInfo.InvariantCulture),
                copies.Title ?? first.Reservation.Title,
                barcodes,
                ReturnRules.ToResponse(first.Patron),
                first.Reservation.ReservedOn));
        }

        var ordered = rows
            .OrderBy(row => row.ReservedOn)
            .ThenBy(row => int.Parse(row.TitleId, CultureInfo.InvariantCulture))
            .ToList();
        return ApplicationResult<ReservationsToFetchResponse>.Success(new ReservationsToFetchResponse(
            ordered.Count,
            [.. ordered.Skip((page.Number - 1) * page.Size).Take(page.Size)]));
    }
}
