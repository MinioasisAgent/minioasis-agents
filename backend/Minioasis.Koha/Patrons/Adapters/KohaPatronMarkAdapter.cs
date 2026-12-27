using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Stores the patron attribute <c>TERMINATED</c> of brief 030 (rule 6), and translates Koha's answer (ER-010). The
/// write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The request is built here, as in <c>KohaMembershipAdapter</c>, so that the body holds exactly the type and the
/// value. The path, method, and body come from <c>addPatronAttribute</c> in <c>contracts/patrons.openapi.json</c>
/// (EX-001). Koha answers 201 to a stored attribute (test Koha, 26.11). No log line holds a value.
/// </remarks>
internal sealed class KohaPatronMarkAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPatronMarkAdapter> logger) : IPatronMarkGateway
{
    public async Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        decimal? donated,
        string? explanation,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.Terminated,
            ["value"] = KohaTerminatedValue.Format(on, reason, donated, explanation),
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}/extended_attributes"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw KohaFailures.Status(logger, Operation("addPatronAttribute", patronId), (int)response.StatusCode);
        }
    }

    private static string Operation(string kohaOperation, PatronId patronId) =>
        $"{kohaOperation} for a mark of patron {patronId}";
}
