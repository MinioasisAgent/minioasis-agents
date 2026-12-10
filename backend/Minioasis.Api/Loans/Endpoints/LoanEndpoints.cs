using Minioasis.Api.Loans.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;

namespace Minioasis.Api.Loans.Endpoints;

internal static class LoanEndpoints
{
    public static IEndpointRouteBuilder MapLoanEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/patrons/{id}/loans", ListPatronLoansAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/loans", CheckOutBookAsync);
        return endpoints;
    }

    private static async Task<IResult> ListPatronLoansAsync(
        string id,
        IListPatronLoansUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new ListPatronLoansRequest(id), cancellationToken), context);

    private static async Task<IResult> CheckOutBookAsync(
        string id,
        ICheckOutBookUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonCheckOutBookRequestMapper.ReadAsync(id, context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            loan => loan,
            StatusCodes.Status201Created);
    }
}
