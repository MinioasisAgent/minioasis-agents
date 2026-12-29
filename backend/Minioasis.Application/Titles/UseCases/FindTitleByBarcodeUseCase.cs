using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Finds the title of the copy that has a barcode (<c>findTitleByBarcode</c>, brief 059, part 3). The barcode is
/// checked without a call to Koha (rule 1).
/// </summary>
public sealed class FindTitleByBarcodeUseCase(IFindTitleByBarcodeGateway gateway) : IUseCase<FindTitleByBarcodeRequest, TitleOfCopyResponse>
{
    public async Task<ApplicationResult<TitleOfCopyResponse>> ExecuteAsync(
        FindTitleByBarcodeRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Barcode is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest, TitleRules.NoMetadata);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(TitleErrorDefinitions.InvalidBarcode, TitleRules.NoMetadata);
        }

        return await gateway.FindTitleByBarcodeAsync(barcode, cancellationToken) is { } title
            ? ApplicationResult<TitleOfCopyResponse>.Success(new TitleOfCopyResponse(title.Id.ToString(), title.Title))
            : Failure(TitleErrorDefinitions.BarcodeNotFound, new Dictionary<string, string> { ["barcode"] = barcode.Value });
    }

    private static ApplicationResult<TitleOfCopyResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleOfCopyResponse>.Failure(new ApplicationError(definition, metadata));
}
