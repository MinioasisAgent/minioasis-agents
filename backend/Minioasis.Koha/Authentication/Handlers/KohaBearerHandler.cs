using Minioasis.Koha.Authentication.Providers;
using System.Net;
using System.Net.Http.Headers;

namespace Minioasis.Koha.Authentication.Handlers;

/// <summary>
/// Attaches the access token. After a 401 the token is discarded, so that the next request gets a new one (brief 003,
/// behavior 11). Only a GET is then sent once more with a new token (EX-009); no other method is ever sent again
/// (EX-010). A wait for a token that is cancelled passes up unchanged, so that the deadline handler above reports
/// the end of the deadline as Koha being unavailable and the caller leaving as a cancellation (EX-011, ER-009).
/// </summary>
internal sealed class KohaBearerHandler(KohaAccessTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await tokens.GetAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        // token is invalid. Retry if and only if the request is GET.
        // It might be too conservative. Might consider to retry all types of requests.
        // Written on 11 Dec 2026
        tokens.Invalidate(token);
        if (request.Method != HttpMethod.Get)
        {
            return response;
        }

        response.Dispose();
        var retry = CreateRetry(request, await tokens.GetAsync(cancellationToken));
        return await base.SendAsync(retry, cancellationToken);
    }

    // It does not copy CONTENT because only GET operations are retried. See SendAsync
    private static HttpRequestMessage CreateRetry(HttpRequestMessage original, string token)
    {
        var retry = new HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy,
        };

        foreach (var header in original.Headers.Where(header => header.Key != "Authorization"))
        {
            retry.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var option in original.Options)
        {
            retry.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        }

        retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return retry;
    }
}
