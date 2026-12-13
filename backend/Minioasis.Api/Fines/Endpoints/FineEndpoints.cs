using Minioasis.Api.Fines.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;

namespace Minioasis.Api.Fines.Endpoints;

/// <summary>
/// The routes of brief 022: what a patron owes, the charges and the credits, a payment, and a waiver; and the deferral
/// of a charge of brief 030. The query
/// parameters reach Application as text, which decides whether they are whole numbers in range (CD-002).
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
        endpoints.MapPost("/api/v1/patrons/{id}/fines/charges/{chargeId}/deferral", DeferChargeAsync);
        endpoints.MapDelete("/api/v1/patrons/{id}/fines/charges/{chargeId}/deferral", UndeferChargeAsync);
        return endpoints;
    }

    private static async Task<IResult> GetPatronFinesAsync(
        string id,
        IGetPatronFinesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new GetPatronFinesRequest(id), cancellationToken), context);

    private static async Task<IResult> ListPatronChargesAsync(
        string id,
        IListPatronChargesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListPatronChargesRequest(id, context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> ListPatronCreditsAsync(
        string id,
        IListPatronCreditsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListPatronCreditsRequest(id, context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> PayFinesAsync(
        string id,
        IPayFinesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonPayFinesRequestMapper.ReadAsync(id, context.Request, cancellationToken);
        return mapper.MapNoContent(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> WaiveChargeAsync(
        string id,
        string chargeId,
        IWaiveChargeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new WaiveChargeRequest(id, chargeId), cancellationToken), context);

    private static async Task<IResult> DeferChargeAsync(
        string id,
        string chargeId,
        IDeferChargeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.DeferAsync(new ChargeDeferralRequest(id, chargeId), cancellationToken), context);

    private static async Task<IResult> UndeferChargeAsync(
        string id,
        string chargeId,
        IUndeferChargeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.UndeferAsync(new ChargeDeferralRequest(id, chargeId), cancellationToken), context);
}
