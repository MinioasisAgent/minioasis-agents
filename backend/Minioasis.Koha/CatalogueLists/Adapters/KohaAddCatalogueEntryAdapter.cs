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
/// Creates a vendor in Koha with a name and the type of a catalogue list, and nothing else (<c>addVendor</c>), and
/// translates Koha's answer into an outcome (brief 026, rule 7; ER-010). The request is sent one time and is never
/// repeated (EX-010). Koha answered 201 to such a request (test Koha, 26.11, 2026-12-11).
/// </summary>
internal sealed partial class KohaAddCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddCatalogueEntryAdapter> logger) : IAddCatalogueEntryGateway
{
    public async Task<AddCatalogueEntryGatewayResult> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        var client = new GeneratedKohaVendorClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };
        var vendor = new Vendor
        {
            Name = name,
            Type = KohaVendorTypes.Of(list),
        };

        try
        {
            var created = await client.AddVendorAsync(vendor, cancellationToken);
            return created.Id > 0
                ? AddCatalogueEntryGatewayResult.Added(created.Id)
                : Failed(AddCatalogueEntryOutcome.InvalidResponse, list, statusCode: 201);
        }
        catch (KohaServiceException exception)
        {
            return Failed(Translate(exception.StatusCode), list, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(AddCatalogueEntryOutcome.AuthenticationFailed, list, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(AddCatalogueEntryOutcome.Unavailable, list, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(AddCatalogueEntryOutcome.Unavailable, list, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 013, rule 10, which brief 026, rule 7, applies, for an answer of Koha that is not a
    /// usable 201. A 201 whose body cannot be read is an invalid response.
    /// </summary>
    private static AddCatalogueEntryOutcome Translate(int status) => status switch
    {
        401 or 403 => AddCatalogueEntryOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => AddCatalogueEntryOutcome.Unavailable,
        _ => AddCatalogueEntryOutcome.InvalidResponse,
    };

    private AddCatalogueEntryGatewayResult Failed(AddCatalogueEntryOutcome outcome, CatalogueList list, int? statusCode)
    {
        LogFailure(list, outcome, statusCode);
        return AddCatalogueEntryGatewayResult.Failed(outcome);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addVendor failed for the catalogue list {List}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(CatalogueList list, AddCatalogueEntryOutcome outcome, int? kohaStatus);
}
