using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.History.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.TelegramLinks.TestDoubles;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.TelegramLinks.Endpoints;

/// <summary>
/// The two routes of brief 062 through the real endpoints, mapper, and use cases, with only the gateways replaced
/// (TS-005), and with the real adapter when the database is missing or does not answer.
/// </summary>
public sealed class TelegramLinkEndpointsTests
{
    private const string SearchRoute = "/api/v1/telegram-links/search";
    private const string EveryLink = """{"text":null,"page":1,"pageSize":20}""";

    private readonly FakeTelegramLinkGateway links = new();
    private readonly FakeHistoryGateway koha = new();

    [Fact]
    public async Task Search_returns_200_with_the_total_and_each_link_in_the_shape_of_the_contract()
    {
        links.Found = new ListedPage<TelegramLink>(
            21,
            [
                new TelegramLink(123456789, 51, true, new DateTimeOffset(2026, 12, 20, 7, 2, 11, TimeSpan.Zero)),
                new TelegramLink(-1001234567890123, 99, false, new DateTimeOffset(2026, 12, 19, 7, 0, 0, TimeSpan.Zero)),
            ]);
        koha.Patrons = [new HistoryPerson(51, "415", "Mei Ling", "Tan")];
        await using var factory = Host();

        using var response = await SearchAsync(factory, """{"text":"0415","page":2,"pageSize":19}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "total": 21, "links": [
                      { "chatId": "123456789", "patron": { "id": "51", "cardNumber": "415", "name": "Mei Ling Tan" }, "reminder": true, "registeredAt": "2026-12-20T15:02:11+08:00" },
                      { "chatId": "-1001234567890123", "patron": null, "reminder": false, "registeredAt": "2026-12-19T15:00:00+08:00" }
                    ] }
                    """),
                body),
            body?.ToJsonString());
        Assert.Equal([(new TelegramLinkFilter(415, 51), 2, 19)], links.Listed);
        AssertLogHoldsNoneOf(factory, "Mei Ling", "0415");
    }

    [Theory]
    [InlineData("""{"text":null,"page":0,"pageSize":20}""", "telegram_links.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100.")]
    [InlineData("""{"text":"Tan","page":1,"pageSize":20}""", "telegram_links.invalid_search", "Invalid search", "Type a card number or a chat ID in digits only.")]
    public async Task Search_refuses_invalid_input_with_the_texts_of_the_brief(string request, string code, string title, string detail)
    {
        await using var factory = Host();

        using var response = await SearchAsync(factory, request);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
    }

    [Theory]
    [InlineData("""{"text":null,"page":1}""")]
    [InlineData("""{"text":415,"page":1,"pageSize":20}""")]
    public async Task Search_refuses_a_body_that_is_not_in_the_form_of_the_contract(string request)
    {
        await using var factory = Host();

        using var response = await SearchAsync(factory, request);

        await ProblemAssert.IsInvalidRequestAsync(response);
    }

    [Fact]
    public async Task Rule_7_a_removal_returns_204_and_logs_the_chat_the_patron_number_and_the_card_number_but_no_name()
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Removed(51);
        koha.Patrons = [new HistoryPerson(51, "415", "Mei Ling", "Tan")];
        await using var factory = Host();

        using var response = await DeleteAsync(factory, "-1001234567890123");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([-1001234567890123], links.Removed);
        var line = Assert.Single(factory.Logs.Entries, entry => entry.Values.ContainsKey("ChatId"));
        Assert.Equal((-1001234567890123L, 51, "415"), (line.Values["ChatId"], line.Values["PatronNumber"], line.Values["CardNumber"]));
        AssertLogHoldsNoneOf(factory, "Mei Ling");
    }

    [Fact]
    public async Task Rule_7_a_removal_whose_card_number_is_not_known_is_logged_without_it()
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Removed(51);
        await using var factory = Host();

        using var response = await DeleteAsync(factory, "7");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var line = Assert.Single(factory.Logs.Entries, entry => entry.Values.ContainsKey("ChatId"));
        Assert.Equal((7L, 51), (line.Values["ChatId"], line.Values["PatronNumber"]));
        Assert.False(line.Values.ContainsKey("CardNumber"));
    }

    [Fact]
    public async Task A_removal_of_an_unknown_chat_is_404_and_logs_no_removal()
    {
        await using var factory = Host();

        using var response = await DeleteAsync(factory, "7");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "telegram_links.not_found", "Chat not found", "This chat was already removed.");
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Values.ContainsKey("ChatId"));
    }

    [Fact]
    public async Task A_removal_of_something_that_is_no_chat_id_is_400()
    {
        await using var factory = Host();

        using var response = await DeleteAsync(factory, "abc");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "telegram_links.invalid_identifier", "Invalid chat ID", "The chat ID must be a whole number.");
    }

    /// <summary>
    /// Without the two settings of the database, and with a database that does not answer, the backend starts, the two
    /// routes answer the masked 503, and another action works. Nothing listens on port 1.
    /// </summary>
    [Theory]
    [InlineData(null, null)]
    [InlineData("127.0.0.1:1", "a-password")]
    public async Task Rule_9_without_mariadb_only_the_telegram_routes_fail(string? address, string? password)
    {
        await using var factory = new ApiTestHostFactory(
            services =>
            {
                services.RemoveAll<IHistoryGateway>();
                services.AddSingleton<IHistoryGateway>(koha);
            },
            new Dictionary<string, string?>
            {
                ["MINIOASIS_TELEGRAM_DB_ADDRESS"] = address,
                ["MINIOASIS_TELEGRAM_DB_PASSWORD"] = password,
            });

        using var search = await SearchAsync(factory, EveryLink);
        using var removal = await DeleteAsync(factory, "7");
        using var history = await PostAsync(
            factory, "/api/v1/history/search", """{"events":[],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""");

        await ProblemAssert.IsMaskedAsync(search, HttpStatusCode.ServiceUnavailable);
        await ProblemAssert.IsMaskedAsync(removal, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        AssertLogHoldsNoneOf(factory, "a-password");
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private ApiTestHostFactory Host() =>
        new(services =>
        {
            services.RemoveAll<ITelegramLinkGateway>();
            services.AddSingleton<ITelegramLinkGateway>(links);
            services.RemoveAll<IHistoryGateway>();
            services.AddSingleton<IHistoryGateway>(koha);
        });

    private static void AssertLogHoldsNoneOf(ApiTestHostFactory factory, params string[] texts) =>
        Assert.All(
            factory.Logs.Entries,
            entry => Assert.All(texts, text => Assert.DoesNotContain(text, $"{entry.Message} {entry.Exception}", StringComparison.Ordinal)));

    private static Task<HttpResponseMessage> SearchAsync(ApiTestHostFactory factory, string body) => PostAsync(factory, SearchRoute, body);

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string route, string body) =>
        factory.CreateStaffClient().PostAsync(route, new StringContent(body, Encoding.UTF8, "application/json"), Cancellation);

    private static Task<HttpResponseMessage> DeleteAsync(ApiTestHostFactory factory, string chatId) =>
        factory.CreateStaffClient().DeleteAsync($"/api/v1/telegram-links/{chatId}", Cancellation);
}
