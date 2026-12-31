using Minioasis.Api.Deposits.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;

namespace Minioasis.Api.Deposits.Endpoints;

/// <summary>
/// The routes of brief 060: collecting or handing back the deposit difference, and finishing a deposit movement that
/// stopped half-way.
/// </summary>
internal static class DepositEndpoints
{
    public static IEndpointRouteBuilder MapDepositEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/patrons/{id}/deposit/settlement", SettleDepositAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/deposit/completion", FinishDepositAsync);
        return endpoints;
    }

    private static async Task<IResult> SettleDepositAsync(
        string id,
        SettleDepositRequestBody body,
        SettleDepositUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new SettleDepositRequest(id, body.Difference), cancellationToken), context);

    private static async Task<IResult> FinishDepositAsync(
        string id,
        FinishDepositUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new FinishDepositRequest(id), cancellationToken), context);
}
