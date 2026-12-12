using Minioasis.Api.Reservations.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.UseCases;

namespace Minioasis.Api.Reservations.Endpoints;

internal static class ReservationEndpoints
{
    public static IEndpointRouteBuilder MapReservationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/patrons/{id}/reservations", ListPatronReservationsAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/reservations", PlaceReservationAsync);
        endpoints.MapDelete("/api/v1/patrons/{id}/reservations/{reservationId}", CancelReservationAsync);
        endpoints.MapGet("/api/v1/reservations/ready", ListReadyReservationsAsync);
        return endpoints;
    }

    private static async Task<IResult> ListPatronReservationsAsync(
        string id,
        IListPatronReservationsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new ListPatronReservationsRequest(id), cancellationToken), context);

    private static async Task<IResult> PlaceReservationAsync(
        string id,
        IPlaceReservationUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonPlaceReservationRequestMapper.ReadAsync(id, context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            reservation => reservation,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> CancelReservationAsync(
        string id,
        string reservationId,
        ICancelReservationUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new CancelReservationRequest(id, reservationId), cancellationToken), context);

    /// <summary>
    /// Lists one page of the books ready for pickup. The query parameters reach Application as text, which decides
    /// whether they are whole numbers in range (brief 023, part 3, rule 1; CD-002).
    /// </summary>
    private static async Task<IResult> ListReadyReservationsAsync(
        IListReadyReservationsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListReadyReservationsRequest(context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }
}
