using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Finds the title of a copy by the copy's exact barcode with one <c>listItems</c> request, as checking out a book
/// does, and translates Koha's answer (brief 059, rules 2 and 3; ER-010). An item without a positive
/// <c>biblio_id</c> is an invalid response. No log line holds the barcode.
/// </summary>
internal sealed class KohaFindTitleByBarcodeAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaFindTitleByBarcodeAdapter> logger) : IFindTitleByBarcodeGateway
{
    private const string Operation = "listItems in titles.find_by_barcode";

    public async Task<TitleOfCopy?> FindTitleByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        var item = await KohaItemByBarcode.FindAsync(
            httpClientFactory.CreateClient(KohaClientNames.Api),
            options.Value.ApiBaseAddress,
            barcode,
            logger,
            Operation,
            cancellationToken);
        if (item is null)
        {
            return null;
        }

        return item.BibliographicRecordId is { } number && TitleId.TryCreate(number, out var titleId)
            ? new TitleOfCopy(titleId, item.Title)
            : throw KohaFailures.InvalidAnswer(logger, Operation, 200);
    }
}
