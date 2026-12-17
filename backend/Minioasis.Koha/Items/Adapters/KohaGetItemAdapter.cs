using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Koha.Generated.Items;
using Minioasis.Koha.Generated.Items.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;

namespace Minioasis.Koha.Items.Adapters;

/// <summary>
/// Reads one item from Koha (<c>getItem</c>) and translates Koha's answer (ER-010).
/// </summary>
internal sealed class KohaGetItemAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetItemAdapter> logger) : IGetItemGateway
{
    private const string Operation = "getItem";

    public async Task<GetItemResponse?> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemId);

        var client = new GeneratedKohaItemClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        Item item;
        try
        {
            item = await client.GetItemAsync(itemId.Value, cancellationToken);
        }
        catch (KohaServiceException<Error> exception) when (exception is { StatusCode: 404, Result.Error_code: "not_found" })
        {
            return null;
        }
        catch (KohaServiceException exception)
        {
            // The translation table of brief 001, part 3. A 401 arrives here only after the one retry.
            throw KohaFailures.Status(logger, Operation, exception.StatusCode);
        }

        if (item.Item_id <= 0 || item.Biblio_id <= 0)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation, 200);
        }

        return new GetItemResponse(
            item.Item_id.ToString(CultureInfo.InvariantCulture),
            item.Biblio_id.ToString(CultureInfo.InvariantCulture),
            item.External_id,
            item.Callnumber);
    }
}
