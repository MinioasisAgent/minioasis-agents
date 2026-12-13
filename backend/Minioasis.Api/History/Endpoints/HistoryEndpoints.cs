using Minioasis.Api.History.Bodies;
using Minioasis.Api.History.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.History.UseCases;

namespace Minioasis.Api.History.Endpoints;

/// <summary>
/// The route of brief 034, part 3.
/// </summary>
internal static class HistoryEndpoints
{
    public static IEndpointRouteBuilder MapHistoryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/history/search", SearchHistoryAsync);
        return endpoints;
    }

    private static async Task<IResult> SearchHistoryAsync(
        ISearchHistoryUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonSearchHistoryRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, HistoryPageBody.From);
    }
}
