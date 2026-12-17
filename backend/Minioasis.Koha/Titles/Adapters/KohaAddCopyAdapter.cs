using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Generated.Biblios;
using Minioasis.Koha.Generated.Biblios.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Creates a copy of a title in Koha (<c>addBiblioItem</c>) and translates Koha's answer (brief 013, rule 10;
/// ER-010). The request is sent one time and is never repeated (rule 9; EX-010).
/// </summary>
/// <remarks>
/// The copy is sent without an item type, so that Koha gives it the title's material type, and with the library
/// <c>MINIOASIS_KOHA_LIBRARY_ID</c> as its home and holding library (brief 013, part 4). Its source, the number of an
/// entry of the source list (brief 032, part 3), is the item's <c>acquisition_source</c>, which is left out when the
/// copy has none (brief 026, decision 3). Its price is the item's
/// <c>replacement_price</c>, which is left out when the copy has none (brief 031, decision 1). The generated client
/// sends the price as a double, which holds every price of rule 1 closely enough that its shortest form is the price.
/// </remarks>
internal sealed class KohaAddCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddCopyAdapter> logger) : IAddCopyGateway
{
    public async Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copy);

        var client = new GeneratedKohaBiblioClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };
        var item = new Item
        {
            External_id = copy.Barcode,
            Callnumber = copy.ShelfMark,
            Acquisition_source = copy.SourceId,
            Replacement_price = (double?)copy.Price,
            Home_library_id = options.Value.LibraryId,
            Holding_library_id = options.Value.LibraryId,
        };

        try
        {
            var created = await client.AddBiblioItemAsync(titleId.Value, item, cancellationToken);
            return created.Item_id > 0
                ? AddCopyGatewayResult.Added(new StoredCopy(
                    created.Item_id,
                    created.External_id,
                    created.Callnumber,
                    KohaCopySource.Read(created.Acquisition_source),
                    created.Replacement_price is > 0 and var price ? (decimal)price : null))
                : throw KohaFailures.InvalidAnswer(logger, Operation(titleId), 201);
        }
        catch (KohaServiceException exception) when (exception.StatusCode is 409 or 404)
        {
            // Brief 013, rule 10.
            return AddCopyGatewayResult.Failed(
                exception.StatusCode == 409 ? AddCopyOutcome.BarcodeInUse : AddCopyOutcome.TitleNotFound);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation(titleId), exception.StatusCode);
        }
    }

    private static string Operation(TitleId titleId) => $"addBiblioItem in titles.add_copy for title {titleId}";
}
