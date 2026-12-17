using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Renewals.Adapters;

/// <summary>
/// Finds the item to renew by its exact barcode with one <c>listItems</c> request, as checking out a book does, and
/// translates Koha's answer (brief 021, rule 3; ER-010). No log line holds the barcode.
/// </summary>
internal sealed class KohaFindItemByBarcodeAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaFindItemByBarcodeAdapter> logger) : IFindItemByBarcodeGateway
{
    public async Task<ItemId?> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(barcode);

        var item = await KohaItemByBarcode.FindAsync(
            httpClientFactory.CreateClient(KohaClientNames.Api),
            options.Value.ApiBaseAddress,
            barcode,
            logger,
            "listItems in renewals.renew_by_barcode",
            cancellationToken);
        return item?.ItemId;
    }
}
