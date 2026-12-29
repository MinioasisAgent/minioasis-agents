using Microsoft.Extensions.DependencyInjection;
using Minioasis.Api.Tests.Shared.TestDoubles;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Shared.Requests;

/// <summary>
/// The one answer to a JSON body that ASP.NET cannot bind, on every route that takes one, through the unmodified host
/// (TS-005). Only the network under Koha's two HTTP clients is replaced, so a call to Koha of any kind would be seen.
/// </summary>
public sealed class JsonRequestBodyTests
{
    // The names of Koha's HTTP clients (Minioasis.Koha, KohaClientNames), which Api tests cannot see.
    private const string OAuthClient = "Minioasis.Koha.OAuth";
    private const string ApiClient = "Minioasis.Koha.Api";

    /// <summary>Each route that takes a JSON body, with a body whose one field has the wrong JSON type.</summary>
    private static readonly (string Method, string Path, string WrongType)[] Routes =
    [
        ("POST", "/api/v1/patrons", """{"firstName":5}"""),
        ("POST", "/api/v1/patrons/search", """{"text":"tan","page":"1","pageSize":20}"""),
        ("PUT", "/api/v1/patrons/42", """{"lastName":["Tan"]}"""),
        ("POST", "/api/v1/patrons/42/termination", """{"reason":"moved","owed":"0"}"""),
        ("POST", "/api/v1/patron-types", """{"name":"Gold","bookLimit":"3"}"""),
        ("PUT", "/api/v1/patron-types/GOLD/limits", """{"bookLimit":true}"""),
        ("POST", "/api/v1/patrons/42/loans", """{"barcode":1234}"""),
        ("POST", "/api/v1/patrons/42/renewals", """{"barcode":{}}"""),
        ("POST", "/api/v1/returns", """{"barcode":1234}"""),
        ("POST", "/api/v1/patrons/42/reservations", """{"titleId":7}"""),
        ("POST", "/api/v1/patrons/42/fines/payment", """{"amount":"5.00"}"""),
        ("POST", "/api/v1/patrons/42/fines/charges/153/waiver", """{"reason":5}"""),
        ("POST", "/api/v1/patrons/42/membership/upgrade", """{"patronTypeId":"GOLD","amount":"30","expiryDate":"2027-01-01"}"""),
        ("POST", "/api/v1/patrons/42/membership/renewal", """{"patronTypeId":5}"""),
        ("POST", "/api/v1/history/search", """{"events":"returned"}"""),
        ("POST", "/api/v1/titles", """{"title":"x","noIsbn":"true"}"""),
        ("POST", "/api/v1/titles/search", """{"text":219,"page":1,"pageSize":20}"""),
        ("PUT", "/api/v1/titles/42", """{"languageIds":"chi"}"""),
        ("POST", "/api/v1/titles/42/copies", """{"barcode":"B1","price":"9.90"}"""),
        ("PUT", "/api/v1/titles/42/copies/7", """{"barcode":12}"""),
        ("POST", "/api/v1/series/search", """{"text":"","page":"1","pageSize":20}"""),
        ("POST", "/api/v1/series", """{"name":5}"""),
        ("PUT", "/api/v1/series/3", """{"name":["A"]}"""),
    ];

    public static TheoryData<string, string, string, string> Bodies()
    {
        var data = new TheoryData<string, string, string, string>();
        foreach (var (method, path, wrongType) in Routes)
        {
            data.Add(method, path, "not JSON", """{"name":""");
            data.Add(method, path, "not an object", "[]");
            data.Add(method, path, "a value of the wrong type", wrongType);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Bodies))]
    public async Task A_body_that_cannot_be_bound_answers_400_invalid_request_without_calling_koha(
        string method,
        string path,
        string name,
        string body)
    {
        var koha = new CountingHandler();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, method, path, Encoding.UTF8.GetBytes(body), "application/json");

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls == 0, name);
    }

    public static TheoryData<string, byte[]?, string?> OtherBodies => new()
    {
        { "no body", null, null },
        { "an empty body", [], "application/json" },
        { "JSON null", "null"u8.ToArray(), "application/json" },
        { "a JSON string", "\"MO-0001\""u8.ToArray(), "application/json" },
        { "another content type", """{"barcode":"MO-0001"}"""u8.ToArray(), "text/plain" },
        { "no content type", """{"barcode":"MO-0001"}"""u8.ToArray(), null },
        { "an unpaired surrogate", """{"barcode":"MO\ud800"}"""u8.ToArray(), "application/json" },
        { "bytes that are not UTF-8", [.. "{\"barcode\":\"MO"u8, 0xFF, .. "\"}"u8], "application/json" },
    };

    [Theory]
    [MemberData(nameof(OtherBodies))]
    public async Task Any_other_body_that_is_not_a_json_object_answers_400_invalid_request_without_calling_koha(
        string name,
        byte[]? body,
        string? contentType)
    {
        var koha = new CountingHandler();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, "POST", "/api/v1/patrons/42/loans", body, contentType);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls == 0, name);
    }

    [Fact]
    public async Task A_number_with_a_huge_exponent_answers_400_invalid_request_at_once()
    {
        var koha = new CountingHandler();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(
            factory,
            "POST",
            "/api/v1/patrons/42/fines/payment",
            """{"amount":1e999999999}"""u8.ToArray(),
            "application/json").WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        ApiTestHostFactory factory,
        string method,
        string path,
        byte[]? body,
        string? contentType)
    {
        using var content = body is null ? null : new ByteArrayContent(body);
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = content };
        return await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static ApiTestHostFactory HostWith(CountingHandler koha) =>
        new(services =>
        {
            services.AddHttpClient(OAuthClient).ConfigurePrimaryHttpMessageHandler(() => koha);
            services.AddHttpClient(ApiClient).ConfigurePrimaryHttpMessageHandler(() => koha);
        });

    private sealed class CountingHandler : HttpMessageHandler
    {
        private int calls;

        public int Calls => Volatile.Read(ref calls);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }

        // The host disposes each handler that it builds; the test reads the count afterwards.
        protected override void Dispose(bool disposing)
        {
        }
    }
}
