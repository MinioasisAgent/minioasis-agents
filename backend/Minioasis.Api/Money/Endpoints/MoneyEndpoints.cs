using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.UseCases;

namespace Minioasis.Api.Money.Endpoints;

/// <summary>
/// The two searches of the page "Money" (brief 061, part 3).
/// </summary>
internal static class MoneyEndpoints
{
    public static IEndpointRouteBuilder MapMoneyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/money/search", SearchMoneyAsync);
        endpoints.MapPost("/api/v1/money/deposits/search", SearchDepositsHeldAsync);
        return endpoints;
    }

    private static async Task<IResult> SearchMoneyAsync(
        SearchMoneyRequest request,
        SearchMoneyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);

    private static async Task<IResult> SearchDepositsHeldAsync(
        SearchDepositsHeldRequest request,
        SearchDepositsHeldUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
}
