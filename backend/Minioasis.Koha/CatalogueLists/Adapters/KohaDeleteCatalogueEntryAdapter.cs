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
/// Reads a vendor (<c>getVendor</c>) before it is renamed or removed, and deletes it (<c>deleteVendor</c>), and
/// translates Koha's answers (brief 026, rules 4 and 7; brief 033, part 3; ER-010). The delete is sent
/// one time and is never repeated (EX-010). Koha answered 204 to a delete, and 404 to a second delete of the same
/// vendor (test Koha, 26.11, 2026-12-11). Logs hold the vendor's number, which brief 026, part 3, allows.
/// </summary>
internal sealed class KohaDeleteCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaDeleteCatalogueEntryAdapter> logger) : IReadCatalogueEntryGateway, IDeleteCatalogueEntryGateway
{
    public async Task<CatalogueEntryOfList?> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);

        try
        {
            var vendor = await CreateClient().GetVendorAsync(entryId.Value, cancellationToken);
            return vendor.Id == entryId.Value && vendor.Name is { } name
                ? new CatalogueEntryOfList(entryId.Value, name, KohaVendorTypes.ListOf(vendor.Type))
                : throw KohaFailures.InvalidAnswer(logger, Operation("getVendor", entryId), 200);
        }
        catch (KohaServiceException<Error> exception) when (exception is { StatusCode: 404, Result.Error_code: "not_found" })
        {
            // Brief 001, part 3: a 404 is "not found" only when its body has error_code not_found.
            return null;
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation("getVendor", entryId), exception.StatusCode);
        }
    }

    public async Task<bool> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);

        try
        {
            await CreateClient().DeleteVendorAsync(entryId.Value, cancellationToken);
            return true;
        }
        catch (KohaServiceException exception) when (exception.StatusCode == 404)
        {
            // Brief 013, rule 10, which brief 026, rule 7, applies to the delete: Koha's 404 means that the vendor is
            // already gone (rule 4). Every other answer that is not 204, such as 409, is a failure.
            return false;
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation("deleteVendor", entryId), exception.StatusCode);
        }
    }

    private GeneratedKohaVendorClient CreateClient() =>
        new(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

    private static string Operation(string kohaOperation, CatalogueEntryId entryId) =>
        $"{kohaOperation} for vendor {entryId} of a catalogue list";
}
