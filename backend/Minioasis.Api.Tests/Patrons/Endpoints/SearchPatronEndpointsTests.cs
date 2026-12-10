using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

public sealed class SearchPatronEndpointsTests
{
    private const string SearchRoute = "/api/v1/patrons/search";

    [Fact]
    public async Task Returns_200_with_the_total_and_each_patron_and_the_trimmed_text_reaches_koha_without_staff_categories()
    {
        var koha = new FakePatronGateways
        {
            Search = SearchPatronsGatewayResult.Listed(
                73,
                [
                    new FoundPatron("42", "1043", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "M3", "2027-12-04", Expired: false),
                    new FoundPatron("43", null, null, null, null, null, null, "NONE", null, Expired: true),
                ]),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"  tan mei  ","other":1}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "total": 73,
                  "patrons": [
                    { "id": "42", "cardNumber": "1043", "firstName": "Mei Ling", "lastName": "Tan", "chineseName": "陈美玲",
                      "ic": "900101011234", "mobile": "012-345 6789", "patronTypeName": "Patron 3", "expiryDate": "2027-12-04",
                      "expired": false },
                    { "id": "43", "cardNumber": null, "firstName": null, "lastName": null, "chineseName": null, "ic": null,
                      "mobile": null, "patronTypeName": "NONE", "expiryDate": null, "expired": true }
                  ]
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal("tan mei", koha.LastSearch!.Text);
        Assert.Equal(["STAFF"], koha.LastExcludedCategoryCodes);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "array", "[]", "application/json" },
        { "not JSON", "text=tan", "application/json" },
        { "text/plain", """{"text":"tan"}""", "text/plain" },
        { "text missing", """{"query":"tan"}""", "application/json" },
        { "text null", """{"text":null}""", "application/json" },
        { "text number", """{"text":219}""", "application/json" },
        { "text unpaired surrogate", """{"text":"tan\ud800"}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SearchRoute) { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \\t\\u3000 ")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Rule_006_1_returns_400_invalid_search_without_calling_koha(string text)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":"{{text}}"}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_search",
            "Invalid search",
            "Type from 1 to 100 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_006_7_masks_each_koha_failure_of_either_read_and_logs_the_operation(ListOutcome outcome, HttpStatusCode status)
    {
        await using var categories = HostWith(new FakePatronGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) });
        await using var search = HostWith(new FakePatronGateways { Search = SearchPatronsGatewayResult.Failed(outcome) });

        foreach (var factory in new[] { categories, search })
        {
            using var response = await PostAsync(factory, """{"text":"tan"}""");

            await ProblemAssert.IsMaskedAsync(response, status);
            Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("patrons.search", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"text":"tan"}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Logs_neither_the_search_text_nor_a_field_of_a_patron_on_success_or_failure()
    {
        var found = new FakePatronGateways
        {
            Search = SearchPatronsGatewayResult.Listed(1, [new FoundPatron("42", "88123456789012", "FirstZqx06", "LastZqx06", "ChineseZqx06", "ICZqx06", "PhoneZqx06", "M3", "2091-03-17", false)]),
        };
        await using var success = HostWith(found);
        await using var failure = HostWith(new FakePatronGateways { Search = SearchPatronsGatewayResult.Failed(ListOutcome.Unavailable) });

        using var ok = await PostAsync(success, """{"text":"SearchZqx06"}""");
        using var masked = await PostAsync(failure, """{"text":"SearchZqx06"}""");

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, masked.StatusCode);
        var text = string.Join('\n', success.Logs.Entries.Concat(failure.Logs.Entries).Select(entry =>
            string.Join('\n', [entry.Message, .. entry.Values.Select(pair => $"{pair.Key}={pair.Value}"), entry.Exception?.ToString()])));
        Assert.DoesNotContain("Zqx06", text, StringComparison.Ordinal);
        Assert.DoesNotContain("88123456789012", text, StringComparison.Ordinal);
        Assert.DoesNotContain("2091-03-17", text, StringComparison.Ordinal);
    }

    private static ApiTestHostFactory HostWith(FakePatronGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<ISearchPatronsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<ISearchPatronsGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);
    }
}
