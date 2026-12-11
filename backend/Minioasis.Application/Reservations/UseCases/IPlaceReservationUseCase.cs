using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Reservations.UseCases;

public interface IPlaceReservationUseCase
{
    Task<ApplicationResult<PatronReservationResponse>> ExecuteAsync(PlaceReservationRequest request, CancellationToken cancellationToken);
}
