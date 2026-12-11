using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Reservations.UseCases;

public interface IListReadyReservationsUseCase
{
    Task<ApplicationResult<ReadyReservationsResponse>> ExecuteAsync(ListReadyReservationsRequest request, CancellationToken cancellationToken);
}
