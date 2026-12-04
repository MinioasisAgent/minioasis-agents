using System.Collections.Concurrent;
using System.Net;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// Records each request that reaches the test Koha and the status it answered.
/// </summary>
internal sealed class RecordingHandler : DelegatingHandler
{
    private readonly ConcurrentQueue<Exchange> exchanges = new();

    public IReadOnlyList<Exchange> Exchanges => [.. exchanges];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var kohaHeaders = request.Headers
            .Where(header => KohaHeaderNames.Contains(header.Key))
            .ToDictionary(header => header.Key.ToLowerInvariant(), header => string.Join(',', header.Value));
        var response = await base.SendAsync(request, cancellationToken);
        exchanges.Enqueue(new Exchange(
            request.Method,
            request.RequestUri!,
            request.Headers.Authorization?.Scheme,
            body,
            response.StatusCode,
            kohaHeaders));
        return response;
    }

    /// <summary>The headers of Koha's own protocol that a check may assert; none of them holds a credential.</summary>
    private static readonly HashSet<string> KohaHeaderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "x-koha-embed",
        "x-koha-override",
        "x-confirm-not-duplicate",
    };

    public sealed record Exchange(
        HttpMethod Method,
        Uri Uri,
        string? AuthorizationScheme,
        string? Body,
        HttpStatusCode Status,
        IReadOnlyDictionary<string, string> KohaHeaders)
    {
        /// <summary>Leaves out the body, so that a failed assertion that prints an exchange prints no credential.</summary>
        public override string ToString() => $"{Method} {Uri.AbsolutePath} -> {(int)Status}";
    }
}
