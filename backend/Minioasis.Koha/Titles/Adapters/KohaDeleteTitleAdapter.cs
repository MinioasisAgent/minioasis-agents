using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Deletes a bibliographic record (<c>deleteBiblio</c>) and translates Koha's answer (brief 014, rules 7 and 8;
/// ER-010). The request is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives the 204 of
/// <c>deleteBiblio</c> a JSON string as its body, which a generated client requires, while a 204 has no body
/// (RFC 9110, section 15.3.5). It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the path of
/// <c>deleteBiblio</c> in <c>contracts/official_koha_openapi.json</c> (EX-001).
/// </remarks>
internal sealed class KohaDeleteTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaDeleteTitleAdapter> logger) : IDeleteTitleGateway
{
    public async Task<DeleteTitleOutcome> DeleteTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            new Uri(options.Value.ApiBaseAddress, "biblios/" + titleId.Value.ToString(CultureInfo.InvariantCulture)));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;

        // Rule 7: Koha answers 409 for a title that still has items, and 404 for a title that it does not have.
        return status switch
        {
            204 => DeleteTitleOutcome.Deleted,
            409 => DeleteTitleOutcome.HasCopies,
            404 => DeleteTitleOutcome.NotFound,
            _ => throw KohaFailures.Status(logger, $"deleteBiblio in titles.delete for title {titleId}", status),
        };
    }
}
