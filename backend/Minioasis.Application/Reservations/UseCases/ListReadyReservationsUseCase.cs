using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Lists one page of the books ready for pickup (brief 023, part 2, step 7; part 3, rule 1). When Koha's read fails,
/// nothing is returned in part.
/// </summary>
public sealed class ListReadyReservationsUseCase(IListReadyReservationsGateway gateway) : IUseCase<ListReadyReservationsRequest, ReadyReservationsResponse>
{
    public async Task<ApplicationResult<ReadyReservationsResponse>> ExecuteAsync(
        ListReadyReservationsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!ListPage.TryParse(request.Page, request.PageSize, out var page))
        {
            return Failure(ReservationErrorDefinitions.InvalidPage);
        }

        var result = await gateway.ListReadyReservationsAsync(page, cancellationToken);
        return result.IsListed
            ? ApplicationResult<ReadyReservationsResponse>.Success(
                new ReadyReservationsResponse(result.Total, [.. result.Reservations.Select(ReservationRules.ToResponse)]))
            : Failure(ListRules.ErrorOf(result.Outcome));
    }

    private static ApplicationResult<ReadyReservationsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<ReadyReservationsResponse>.Failure(
            new ApplicationError(definition, ReservationOperationNames.ListReady, new Dictionary<string, string>()));
}
