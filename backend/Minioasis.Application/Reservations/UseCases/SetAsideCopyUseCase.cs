using Minioasis.Application.Loans.Models;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Sets a copy on the shelf aside for the first patron in its title's queue (brief 023, part 2, step 12; part 3, rule
/// 11).
/// </summary>
/// <remarks>
/// The barcode is checked without a call to Koha. Two reads follow, each of which can end the request before anything is
/// written: the copy, and its title's reservations. Only a copy on the shelf of a title with a reservation in the queue
/// is checked in, because Koha's check-in would clear a lost status and its charge (decision 10). The gateway then makes
/// the one write, which is never repeated; a second press after a lost answer is refused, because the copy is then named
/// by its reservation (part 5; EX-010). After the copy is set aside, the patron who reserved it is told, and so are the
/// patrons behind that reservation in the queue, who move up one place (brief 038, step 13; rule 7).
/// </remarks>
public sealed class SetAsideCopyUseCase(
    ISetAsideCopyGateway gateway,
    ITitleShelfGateway shelf,
    IPatronNoticeGateway notices) : IUseCase<SetAsideCopyRequest, SetAsideCopyResponse>
{
    public async Task<ApplicationResult<SetAsideCopyResponse>> ExecuteAsync(
        SetAsideCopyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Barcode is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest, ReservationRules.NoMetadata);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(ReservationErrorDefinitions.InvalidBarcode, ReservationRules.NoMetadata);
        }

        var withBarcode = new Dictionary<string, string> { ["barcode"] = barcode.Value };
        var found = await gateway.FindCopyAsync(barcode, cancellationToken);
        if (found is null)
        {
            return Failure(ReservationErrorDefinitions.CopyNotFound, withBarcode);
        }

        var titleReservations = await shelf.ListTitleReservationsAsync(found.TitleId, cancellationToken);
        if (!ReservationRules.IsOnShelf(found.Copy, titleReservations) || !titleReservations.Any(ReservationRules.IsQueued))
        {
            return Failure(ReservationErrorDefinitions.CannotSetAside, withBarcode);
        }

        var result = await gateway.SetAsideAsync(barcode, cancellationToken);
        if (!result.IsSetAside)
        {
            return Failure(ReservationErrorDefinitions.CannotSetAside, withBarcode);
        }

        notices.Send(Notices(found.TitleId, result.Patron, titleReservations));
        return ApplicationResult<SetAsideCopyResponse>.Success(
            new SetAsideCopyResponse(barcode.Value, ReturnRules.ToResponse(result.Patron)));
    }

    /// <summary>
    /// The notices of a copy set aside (brief 038, step 13). The place that Koha filled is the reader's place in the
    /// reservations read before the write; when the answer names no reader, it is found after the action, as for a
    /// return. The title's name and the last day are read after the action too (part 3, "Koha operations").
    /// </summary>
    private static List<PatronNotice> Notices(TitleId titleId, ReturnPatron? reader, IReadOnlyList<StoredReservation> before)
    {
        List<PatronNotice> notices = [];
        int? filledPlace = null;
        if (reader is not null)
        {
            notices.Add(new PatronNotice.ReadyForCollection(reader.Id, reader.CardNumber, titleId, Title: null, LastDay: null));
            filledPlace = before.FirstOrDefault(reservation => reservation.PatronId == reader.Id && reservation.Status is null)?.Priority;
        }

        notices.Add(new PatronNotice.QueueMoved(titleId, Title: null, FromPlace: filledPlace, ToPlace: null));
        return notices;
    }

    private static ApplicationResult<SetAsideCopyResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<SetAsideCopyResponse>.Failure(new ApplicationError(definition, metadata));
}
