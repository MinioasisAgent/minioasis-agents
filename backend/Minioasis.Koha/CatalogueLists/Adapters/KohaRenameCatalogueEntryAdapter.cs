using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Gives a vendor a new name with <c>updateVendor</c>, and translates Koha's answer (brief 033, part 3; ER-010). The request is sent one time and is never repeated (rule 4; EX-010).
/// </summary>
/// <remarks>
/// The request is built here because <c>contracts/vendors.openapi.json</c> has no <c>updateVendor</c>. The path, the
/// method, and the body come from <c>updateVendor</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). The body
/// holds <c>name</c> only: Koha then changes the name and keeps the type (brief 033, decision 1; test Koha, 26.11,
/// 2026-12-13). The body holds the name, so no log line of this class holds it; logs hold the vendor's number, which
/// brief 033, part 3, allows.
/// </remarks>
internal sealed class KohaRenameCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaRenameCatalogueEntryAdapter> logger) : IRenameCatalogueEntryGateway
{
    public async Task<bool> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);
        ArgumentNullException.ThrowIfNull(name);

        var path = string.Create(CultureInfo.InvariantCulture, $"acquisitions/vendors/{entryId.Value}");
        using var content = new StringContent(
            new JsonObject { ["name"] = name }.ToJsonString(),
            new MediaTypeHeaderValue("application/json"));
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = content,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;

        // Brief 013, rule 10, which brief 033 applies to the write: Koha's 404 means that the vendor is gone.
        return status switch
        {
            200 => true,
            404 => false,
            _ => throw KohaFailures.Status(logger, $"updateVendor for vendor {entryId} of a catalogue list", status),
        };
    }
}
