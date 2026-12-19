using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Shared.TestDoubles;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Shared.Errors;

/// <summary>
/// The wiring of a Koha failure through the unmodified host (TS-005): only the network under Koha's two HTTP clients is
/// replaced, so the real adapter, the failure handler of the Koha client, and the one exception handler of Api all take
/// part.
/// </summary>
public sealed class KohaFailureWiringTests
{
    // The names of Koha's HTTP clients (Minioasis.Koha, KohaClientNames), which Api tests cannot see.
    private const string OAuthClient = "Minioasis.Koha.OAuth";
    private const string ApiClient = "Minioasis.Koha.Api";

    private const string Token = """{"access_token":"wiring-token","token_type":"Bearer","expires_in":3600}""";

    [Fact]
    public async Task A_koha_that_cannot_be_reached_answers_503_and_logs_koha_unavailable_with_the_route()
    {
        await using var factory = HostWith(
            oAuth: _ => Answer(HttpStatusCode.OK, Token),
            api: _ => throw new HttpRequestException("No connection could be made."));

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/items/12", TestContext.Current.CancellationToken);

        var traceId = (await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable)).GetProperty("traceId").GetString();
        var entry = Assert.Single(factory.Logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal("koha.unavailable", entry.Values["ErrorCode"]);
        Assert.Equal("HTTP: GET /api/v1/items/{id} => GetItemAsync", entry.Values["Route"]);
        Assert.Equal(traceId, entry.Values["TraceId"]);
    }

    [Fact]
    public async Task A_koha_answer_that_cannot_be_used_answers_502()
    {
        await using var factory = HostWith(
            oAuth: _ => Answer(HttpStatusCode.OK, Token),
            api: _ => Answer(HttpStatusCode.OK, "not json"));

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/items/12", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.BadGateway);
        var entry = Assert.Single(factory.Logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal("koha.invalid_response", entry.Values["ErrorCode"]);
    }

    [Fact]
    public async Task A_failed_token_request_answers_500_and_logs_koha_authentication_failed()
    {
        await using var factory = HostWith(
            oAuth: _ => throw new HttpRequestException("No connection could be made."),
            api: _ => Answer(HttpStatusCode.OK, "{}"));

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/items/12", TestContext.Current.CancellationToken);

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.InternalServerError);
        Assert.Contains(
            factory.Logs.Entries,
            entry => entry.Level == LogLevel.Error && Equals("koha.authentication_failed", entry.Values.GetValueOrDefault("ErrorCode")));
    }

    private static HttpResponseMessage Answer(HttpStatusCode status, string body) =>
        new(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static ApiTestHostFactory HostWith(
        Func<HttpRequestMessage, HttpResponseMessage> oAuth,
        Func<HttpRequestMessage, HttpResponseMessage> api) =>
        new(services =>
        {
            services.AddHttpClient(OAuthClient).ConfigurePrimaryHttpMessageHandler(() => new StubHandler(oAuth));
            services.AddHttpClient(ApiClient).ConfigurePrimaryHttpMessageHandler(() => new StubHandler(api));
        });

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
