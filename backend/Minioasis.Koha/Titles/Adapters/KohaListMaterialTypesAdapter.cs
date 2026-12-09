using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.ItemTypes;
using Minioasis.Koha.Generated.ItemTypes.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads Koha's item types, which are the material types (<c>listItemTypes</c>), and translates Koha's answer into an
/// outcome (brief 013, part 3; ER-010).
/// </summary>
internal sealed partial class KohaListMaterialTypesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListMaterialTypesAdapter> logger) : IListMaterialTypesGateway
{
    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<ListGatewayResult<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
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
            return Failed(KohaStatusFailureMapper.ToFailure(exception.StatusCode), exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    private ListGatewayResult<CatalogueValue> ToResult(IEnumerable<Item_type?> itemTypes)
    {
        var entries = new List<CatalogueValue>();
        foreach (var itemType in itemTypes)
        {
            if (itemType is null || string.IsNullOrEmpty(itemType.Item_type_id))
            {
                return Failed(KohaFailure.InvalidResponse, statusCode: 200);
            }

            entries.Add(new CatalogueValue(itemType.Item_type_id, itemType.Description));
        }

        return ListGatewayResult<CatalogueValue>.Listed(entries);
    }

    private ListGatewayResult<CatalogueValue> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<CatalogueValue>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listItemTypes failed: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
