using Minioasis.Api.Fines.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;

namespace Minioasis.Api.Fines.Endpoints;

/// <summary>
/// The routes of brief 022: what a patron owes, the charges and the credits, a payment, and a waiver; and the two
/// corrections of brief 061. The query parameters reach Application as text, which decides whether they are whole numbers
/// in range (CD-002).
/// </summary>
internal static class FineEndpoints
{
    public static IEndpointRouteBuilder MapFineEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/patrons/{id}/fines", GetPatronFinesAsync);
        endpoints.MapGet("/api/v1/patrons/{id}/fines/charges", ListPatronChargesAsync);
        endpoints.MapGet("/api/v1/patrons/{id}/fines/credits", ListPatronCreditsAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/fines/payment", PayFinesAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver", WaiveChargeAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/fines/charges/{chargeId}/correction", CorrectChargeAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/fines/credits/{creditId}/correction", CorrectCreditAsync);
        return endpoints;
    }

    private static async Task<IResult> GetPatronFinesAsync(
        string id,
        GetPatronFinesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new GetPatronFinesRequest(id), cancellationToken), context);

    private static async Task<IResult> ListPatronChargesAsync(
        string id,
        ListPatronChargesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListPatronChargesRequest(id, context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> ListPatronCreditsAsync(
        string id,
        ListPatronCreditsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListPatronCreditsRequest(id, context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> PayFinesAsync(
        string id,
        PayFinesRequestBody body,
        PayFinesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new PayFinesRequest(id, body.Amount), cancellationToken), context);

    private static async Task<IResult> WaiveChargeAsync(
        string id,
        string chargeId,
        WaiveChargeRequestBody body,
        WaiveChargeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new WaiveChargeRequest(id, chargeId, body.Reason), cancellationToken), context);

    private static async Task<IResult> CorrectChargeAsync(
        string id,
        string chargeId,
        CorrectChargeRequestBody body,
        CorrectChargeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new CorrectChargeRequest(id, chargeId, body.Reason), cancellationToken), context);

    private static async Task<IResult> CorrectCreditAsync(
        string id,
        string creditId,
        CorrectCreditRequestBody body,
        CorrectCreditUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(
            await useCase.ExecuteAsync(new CorrectCreditRequest(id, creditId, body.Reason, body.Amount, body.Correctable), cancellationToken),
            context);
}
