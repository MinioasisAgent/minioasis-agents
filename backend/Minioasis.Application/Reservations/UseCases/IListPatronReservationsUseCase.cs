using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Reservations.UseCases;

public interface IListPatronReservationsUseCase
{
    Task<ApplicationResult<PatronReservationsResponse>> ExecuteAsync(ListPatronReservationsRequest request, CancellationToken cancellationToken);
}
