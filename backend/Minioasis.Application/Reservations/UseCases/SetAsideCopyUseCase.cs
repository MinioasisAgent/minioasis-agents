using Minioasis.Application.Loans.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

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
/// by its reservation (part 5; EX-010).
/// </remarks>
public sealed class SetAsideCopyUseCase(
    ISetAsideCopyGateway gateway,
    ITitleShelfGateway shelf) : IUseCase<SetAsideCopyRequest, SetAsideCopyResponse>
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
        return result.IsSetAside
            ? ApplicationResult<SetAsideCopyResponse>.Success(
                new SetAsideCopyResponse(barcode.Value, ReturnRules.ToResponse(result.Patron)))
            : Failure(ReservationErrorDefinitions.CannotSetAside, withBarcode);
    }

    private static ApplicationResult<SetAsideCopyResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<SetAsideCopyResponse>.Failure(new ApplicationError(definition, metadata));
}
