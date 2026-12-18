using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Koha.Generated.Vendors;
using Minioasis.Koha.Generated.Vendors.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Creates a vendor in Koha with a name and the type of a catalogue list, and nothing else (<c>addVendor</c>), and
/// translates Koha's answer (brief 026, rule 7; ER-010). The request is sent one time and is never
/// repeated (EX-010). Koha answered 201 to such a request (test Koha, 26.11, 2026-12-11).
/// </summary>
internal sealed class KohaAddCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddCatalogueEntryAdapter> logger) : IAddCatalogueEntryGateway
{
    public async Task<int> AddCatalogueEntryAsync(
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
                ? created.Id
                : throw KohaFailures.InvalidAnswer(logger, Operation(list), 201);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation(list), exception.StatusCode);
        }
    }

    private static string Operation(CatalogueList list) => $"addVendor for the catalogue list {list}";
}
