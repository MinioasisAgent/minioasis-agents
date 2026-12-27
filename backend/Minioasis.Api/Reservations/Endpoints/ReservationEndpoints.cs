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
        endpoints.MapGet("/api/v1/reservations/to-fetch", ListReservationsToFetchAsync);
        endpoints.MapPost("/api/v1/reservations/set-aside", SetAsideCopyAsync);
        return endpoints;
    }

    private static async Task<IResult> ListPatronReservationsAsync(
        string id,
        ListPatronReservationsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new ListPatronReservationsRequest(id), cancellationToken), context);

    private static async Task<IResult> PlaceReservationAsync(
        string id,
        PlaceReservationRequestBody body,
        PlaceReservationUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(new PlaceReservationRequest(id, body.TitleId), cancellationToken),
            context,
            reservation => reservation,
            StatusCodes.Status201Created);

    private static async Task<IResult> CancelReservationAsync(
        string id,
        string reservationId,
        CancelReservationUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new CancelReservationRequest(id, reservationId), cancellationToken), context);

    /// <summary>
    /// Lists one page of the books ready for pickup. The query parameters reach Application as text, which decides
    /// whether they are whole numbers in range (brief 023, part 3, rule 1; CD-002).
    /// </summary>
    private static async Task<IResult> ListReadyReservationsAsync(
        ListReadyReservationsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListReadyReservationsRequest(context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    /// <summary>
    /// Lists one page of the reserved titles with a copy on the shelf. The query parameters reach Application as text,
    /// which decides whether they are whole numbers in range (brief 023, part 3, rule 1; CD-002).
    /// </summary>
    private static async Task<IResult> ListReservationsToFetchAsync(
        ListReservationsToFetchUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListReservationsToFetchRequest(context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> SetAsideCopyAsync(
        SetAsideCopyRequestBody body,
        SetAsideCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new SetAsideCopyRequest(body.Barcode), cancellationToken), context);
}
