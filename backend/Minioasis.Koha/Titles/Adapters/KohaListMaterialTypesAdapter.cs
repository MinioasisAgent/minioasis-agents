using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Generated.ItemTypes;
using Minioasis.Koha.Generated.ItemTypes.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads Koha's item types, which are the material types (<c>listItemTypes</c>), and translates Koha's answer (brief 013, part 3; ER-010).
/// </summary>
internal sealed class KohaListMaterialTypesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListMaterialTypesAdapter> logger) : IListMaterialTypesGateway
{
    private const string Operation = "listItemTypes";

    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<IReadOnlyList<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaItemTypeClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var itemTypes = await client.ListItemTypesAsync(
                _match: null,
                _order_by: null,
                _page: null,
                _per_page: EveryEntry,
                q: null,
                cancellationToken);
            return ToResult(itemTypes);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation, exception.StatusCode);
        }
    }

    private List<CatalogueValue> ToResult(IEnumerable<Item_type?> itemTypes)
    {
        var entries = new List<CatalogueValue>();
        foreach (var itemType in itemTypes)
        {
            if (itemType is null || string.IsNullOrEmpty(itemType.Item_type_id))
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, 200);
            }

            entries.Add(new CatalogueValue(itemType.Item_type_id, itemType.Description));
        }

        return entries;
    }
}
