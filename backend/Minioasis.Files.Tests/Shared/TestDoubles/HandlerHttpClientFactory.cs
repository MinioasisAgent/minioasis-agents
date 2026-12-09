using Amazon.Runtime;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// Gives the S3 client a connection that <paramref name="send"/> answers, for the two failures that the real storage
/// cannot be made to produce on demand: a timeout and a connection lost during a request (TS-004).
/// </summary>
internal sealed class HandlerHttpClientFactory(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    : HttpClientFactory
{
    /// <summary>The number of requests that reached the connection.</summary>
    public int Requests => handler.Requests;

    private readonly StubHandler handler = new(send);

    public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(handler, disposeHandler: false);

    public override bool UseSDKHttpClientCaching(IClientConfig clientConfig) => false;

    public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => true;

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        private int requests;

        public int Requests => Volatile.Read(ref requests);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref requests);
            return send(request, cancellationToken);
        }
    }
}
