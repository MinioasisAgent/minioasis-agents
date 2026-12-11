using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.UseCases;

namespace Minioasis.Api.Renewals.Endpoints;

/// <summary>
/// <c>renewLoan</c> and <c>renewLoanByBarcode</c> (brief 021, part 3). Both answer 200 with the renewed loan.
/// </summary>
internal static class RenewalEndpoints
{
    public static IEndpointRouteBuilder MapRenewalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/patrons/{id}/loans/{itemId}/renewal", RenewLoanAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/renewals", RenewLoanByBarcodeAsync);
        return endpoints;
    }

    private static async Task<IResult> RenewLoanAsync(
        string id,
        string itemId,
        IRenewLoanUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new RenewLoanRequest(id, itemId), cancellationToken), context);

    private static async Task<IResult> RenewLoanByBarcodeAsync(
        string id,
        IRenewLoanByBarcodeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var barcode = await JsonBarcodeBody.ReadBarcodeAsync(context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(new RenewLoanByBarcodeRequest(id, barcode), cancellationToken), context);
    }
}
