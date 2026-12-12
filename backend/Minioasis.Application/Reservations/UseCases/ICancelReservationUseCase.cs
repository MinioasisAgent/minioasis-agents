using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Reservations.UseCases;

public interface ICancelReservationUseCase
{
    Task<ApplicationResult<ReservationCancelledResponse>> ExecuteAsync(CancelReservationRequest request, CancellationToken cancellationToken);
}
