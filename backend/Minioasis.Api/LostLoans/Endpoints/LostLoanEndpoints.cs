using Minioasis.Api.Shared.Errors;
using Minioasis.Application.LostLoans.Requests;
using Minioasis.Application.LostLoans.UseCases;

namespace Minioasis.Api.LostLoans.Endpoints;

/// <summary>
/// <c>markLoanLost</c> (brief 039, part 3). It answers 204 without a body.
/// </summary>
internal static class LostLoanEndpoints
{
    public static IEndpointRouteBuilder MapLostLoanEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/patrons/{id}/loans/{itemId}/lost", MarkLoanLostAsync);
        return endpoints;
    }

    private static async Task<IResult> MarkLoanLostAsync(
        string id,
        string itemId,
        MarkLoanLostUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkLoanLostRequest(id, itemId), cancellationToken), context);
}
