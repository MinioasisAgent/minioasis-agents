using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Deletes a bibliographic record (<c>deleteBiblio</c>) and translates Koha's answer into an outcome (brief 014, rules
/// 7 and 8; ER-010). The request is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives the 204 of
/// <c>deleteBiblio</c> a JSON string as its body, which a generated client requires, while a 204 has no body
/// (RFC 9110, section 15.3.5). It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the path of
/// <c>deleteBiblio</c> in <c>contracts/official_koha_openapi.json</c> (EX-001).
/// </remarks>
internal sealed partial class KohaDeleteTitleAdapter(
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

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            return status == 204 ? DeleteTitleOutcome.Deleted : Failed(Translate(status), titleId, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(DeleteTitleOutcome.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(DeleteTitleOutcome.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(DeleteTitleOutcome.Unavailable, titleId, statusCode: null);
        }
    }

    /// <summary>
    /// Rule 7: Koha answers 409 for a title that still has items, and 404 for a title that it does not have. Every
    /// other answer is translated as in brief 013, rule 10.
    /// </summary>
    private static DeleteTitleOutcome Translate(int status) => status switch
    {
        409 => DeleteTitleOutcome.HasCopies,
        404 => DeleteTitleOutcome.NotFound,
        401 or 403 => DeleteTitleOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => DeleteTitleOutcome.Unavailable,
        _ => DeleteTitleOutcome.InvalidResponse,
    };

    private DeleteTitleOutcome Failed(DeleteTitleOutcome outcome, TitleId titleId, int? statusCode)
    {
        if (outcome is not (DeleteTitleOutcome.HasCopies or DeleteTitleOutcome.NotFound))
        {
            LogFailure(titleId.Value, outcome, statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha deleteBiblio failed in titles.delete for title {TitleId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int titleId, DeleteTitleOutcome outcome, int? kohaStatus);
}
