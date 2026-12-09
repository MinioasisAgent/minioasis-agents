using Minioasis.Api.Loans.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;

namespace Minioasis.Api.Loans.Endpoints;

internal static class LoanEndpoints
{
    public static IEndpointRouteBuilder MapLoanEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/members/{id}/loans", ListMemberLoansAsync);
        endpoints.MapPost("/api/v1/members/{id}/loans", LendBookAsync);
        return endpoints;
    }

    private static async Task<IResult> ListMemberLoansAsync(
        string id,
        IListMemberLoansUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new ListMemberLoansRequest(id), cancellationToken), context);

    private static async Task<IResult> LendBookAsync(
        string id,
        ILendBookUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonLendBookRequestMapper.ReadAsync(id, context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            loan => loan,
            StatusCodes.Status201Created);
    }
}
