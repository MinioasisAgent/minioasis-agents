using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Vendors;
using Minioasis.Koha.Generated.Vendors.Contracts;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Reads a vendor (<c>getVendor</c>) before it is renamed or removed, and deletes it (<c>deleteVendor</c>), and
/// translates Koha's answers into outcomes (brief 026, rules 4 and 7; brief 033, part 3; ER-010). The delete is sent
/// one time and is never repeated (EX-010). Koha answered 204 to a delete, and 404 to a second delete of the same
/// vendor (test Koha, 26.11, 2026-12-11). Logs hold the vendor's number, which brief 026, part 3, allows.
/// </summary>
internal sealed partial class KohaDeleteCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaDeleteCatalogueEntryAdapter> logger) : IReadCatalogueEntryGateway, IDeleteCatalogueEntryGateway
{
    public async Task<ReadCatalogueEntryGatewayResult> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);

        try
        {
            var vendor = await CreateClient().GetVendorAsync(entryId.Value, cancellationToken);
            return vendor.Id == entryId.Value && vendor.Name is { } name
                ? ReadCatalogueEntryGatewayResult.Found(KohaVendorTypes.ListOf(vendor.Type), name)
                : ReadFailed(ReadCatalogueEntryOutcome.InvalidResponse, entryId, statusCode: 200);
        }
        catch (KohaServiceException exception)
        {
            return ReadFailed(TranslateRead(exception), entryId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return ReadFailed(ReadCatalogueEntryOutcome.AuthenticationFailed, entryId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ReadFailed(ReadCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ReadFailed(ReadCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
    }

    public async Task<DeleteCatalogueEntryOutcome> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);

        try
        {
            await CreateClient().DeleteVendorAsync(entryId.Value, cancellationToken);
            return DeleteCatalogueEntryOutcome.Deleted;
        }
        catch (KohaServiceException exception)
        {
            return DeleteFailed(TranslateDelete(exception.StatusCode), entryId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return DeleteFailed(DeleteCatalogueEntryOutcome.AuthenticationFailed, entryId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return DeleteFailed(DeleteCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return DeleteFailed(DeleteCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 001, part 3, for the read: a 404 is "not found" only when its body has
    /// <c>error_code</c> <c>not_found</c>. A 401 arrives here only after the one retry.
    /// </summary>
    private static ReadCatalogueEntryOutcome TranslateRead(KohaServiceException exception) => exception.StatusCode switch
    {
        401 or 403 => ReadCatalogueEntryOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => ReadCatalogueEntryOutcome.Unavailable,
        404 when exception is KohaServiceException<Error> { Result.Error_code: "not_found" } => ReadCatalogueEntryOutcome.NotFound,
        _ => ReadCatalogueEntryOutcome.InvalidResponse,
    };

    /// <summary>
    /// The translation of brief 013, rule 10, which brief 026, rule 7, applies to the delete: Koha's 404 means that the
    /// vendor is already gone (rule 4). Every other answer that is not 204, such as 409, is an invalid response.
    /// </summary>
    private static DeleteCatalogueEntryOutcome TranslateDelete(int status) => status switch
    {
        404 => DeleteCatalogueEntryOutcome.NotFound,
        401 or 403 => DeleteCatalogueEntryOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => DeleteCatalogueEntryOutcome.Unavailable,
        _ => DeleteCatalogueEntryOutcome.InvalidResponse,
    };

    private GeneratedKohaVendorClient CreateClient() =>
        new(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

    private ReadCatalogueEntryGatewayResult ReadFailed(ReadCatalogueEntryOutcome outcome, CatalogueEntryId entryId, int? statusCode)
    {
        if (outcome != ReadCatalogueEntryOutcome.NotFound)
        {
            LogFailure("getVendor", entryId.Value, outcome.ToString(), statusCode);
        }

        return ReadCatalogueEntryGatewayResult.Failed(outcome);
    }

    private DeleteCatalogueEntryOutcome DeleteFailed(DeleteCatalogueEntryOutcome outcome, CatalogueEntryId entryId, int? statusCode)
    {
        if (outcome != DeleteCatalogueEntryOutcome.NotFound)
        {
            LogFailure("deleteVendor", entryId.Value, outcome.ToString(), statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {Operation} failed for vendor {VendorId} of a catalogue list: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string operation, int vendorId, string outcome, int? kohaStatus);
}
