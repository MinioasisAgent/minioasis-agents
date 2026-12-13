using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Gives a vendor a new name with <c>updateVendor</c>, and translates Koha's answer into an outcome (brief 033, part 3;
/// ER-010). The request is sent one time and is never repeated (rule 4; EX-010).
/// </summary>
/// <remarks>
/// The request is built here because <c>contracts/vendors.openapi.json</c> has no <c>updateVendor</c>. The path, the
/// method, and the body come from <c>updateVendor</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). The body
/// holds <c>name</c> only: Koha then changes the name and keeps the type (brief 033, decision 1; test Koha, 26.11,
/// 2026-12-13). The body holds the name, so no log line of this class holds it; logs hold the vendor's number, which
/// brief 033, part 3, allows.
/// </remarks>
internal sealed partial class KohaRenameCatalogueEntryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaRenameCatalogueEntryAdapter> logger) : IRenameCatalogueEntryGateway
{
    public async Task<RenameCatalogueEntryOutcome> RenameCatalogueEntryAsync(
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

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            return status == 200 ? RenameCatalogueEntryOutcome.Renamed : Failed(Translate(status), entryId, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(RenameCatalogueEntryOutcome.AuthenticationFailed, entryId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(RenameCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(RenameCatalogueEntryOutcome.Unavailable, entryId, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 013, rule 10, which brief 033 applies to the write: Koha's 404 means that the vendor is
    /// gone. Every other answer that is not 200 is an invalid response.
    /// </summary>
    private static RenameCatalogueEntryOutcome Translate(int status) => status switch
    {
        404 => RenameCatalogueEntryOutcome.NotFound,
        401 or 403 => RenameCatalogueEntryOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => RenameCatalogueEntryOutcome.Unavailable,
        _ => RenameCatalogueEntryOutcome.InvalidResponse,
    };

    private RenameCatalogueEntryOutcome Failed(RenameCatalogueEntryOutcome outcome, CatalogueEntryId entryId, int? statusCode)
    {
        if (outcome != RenameCatalogueEntryOutcome.NotFound)
        {
            LogFailure(entryId.Value, outcome, statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha updateVendor failed for vendor {VendorId} of a catalogue list: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int vendorId, RenameCatalogueEntryOutcome outcome, int? kohaStatus);
}
