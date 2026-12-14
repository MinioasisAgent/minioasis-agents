using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.History.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Results;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.History.Endpoints;

/// <summary>
/// <c>searchHistory</c> through the real endpoint, mapper, and use case, with only the gateway replaced (TS-005).
/// </summary>
public sealed class HistoryEndpointsTests
{
    private const string SearchRoute = "/api/v1/history/search";

    [Fact]
    public async Task Returns_200_with_the_total_and_each_event_in_the_shape_of_the_contract()
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(
                9,
                [
                    new LoggedEvent(At("2026-12-13T15:02:11+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51),
                    new LoggedEvent(At("2026-12-13T15:01:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51),
                    new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Renewed, CopyNumber: 7, PatronNumber: 52),
                    new LoggedEvent(At("2026-12-13T14:59:00+08:00"), HistoryEventKind.TitleAdded, TitleNumber: 42),
                    new LoggedEvent(At("2026-12-13T14:58:00+08:00"), HistoryEventKind.CopyAdded, CopyNumber: 7),
                    new LoggedEvent(At("2026-12-13T14:57:00+08:00"), HistoryEventKind.MarkedLost, CopyNumber: 7),
                    new LoggedEvent(At("2026-12-13T14:56:00+08:00"), HistoryEventKind.MarkedFound, CopyNumber: 7),
                    new LoggedEvent(At("2026-12-13T14:55:00+08:00"), HistoryEventKind.CopyRemoved, CopyNumber: 8, TitleNumber: 43, RemovedBarcode: "B8"),
                    new LoggedEvent(At("2026-12-13T14:40:00+08:00"), HistoryEventKind.TitleRemoved, RemovedTitle: "Old Atlas"),
                ]),
            Copies = ListGatewayResult<HistoryCopy>.Listed([new HistoryCopy(7, "B000123", 42)]),
            Titles = ListGatewayResult<HistoryTitle>.Listed([new HistoryTitle(42, "The Little Prince")]),
            Patrons = ListGatewayResult<HistoryPerson>.Listed([new HistoryPerson(51, "123", "Mei Ling", "Tan")]),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"events":[],"order":"newestFirst","from":"2026-12-01","to":"2026-12-13","page":2,"pageSize":9,"other":1}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        const string Prince = """ "titleId": "42", "title": "The Little Prince", "barcode": "B000123" """;
        const string Tan = """ "patron": { "id": "51", "cardNumber": "123", "name": "Tan, Mei Ling" } """;
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse($$"""
                    { "total": 9, "events": [
                      { "at": "2026-12-13T15:02:11+08:00", "kind": "returned", {{Prince}}, {{Tan}} },
                      { "at": "2026-12-13T15:01:00+08:00", "kind": "checkedOut", {{Prince}}, {{Tan}} },
                      { "at": "2026-12-13T15:00:00+08:00", "kind": "renewed", {{Prince}}, "patron": null },
                      { "at": "2026-12-13T14:59:00+08:00", "kind": "titleAdded", "titleId": "42", "title": "The Little Prince", "barcode": null, "patron": null },
                      { "at": "2026-12-13T14:58:00+08:00", "kind": "copyAdded", {{Prince}}, "patron": null },
                      { "at": "2026-12-13T14:57:00+08:00", "kind": "markedLost", {{Prince}}, "patron": null },
                      { "at": "2026-12-13T14:56:00+08:00", "kind": "markedFound", {{Prince}}, "patron": null },
                      { "at": "2026-12-13T14:55:00+08:00", "kind": "copyRemoved", "titleId": null, "title": null, "barcode": "B8", "patron": null },
                      { "at": "2026-12-13T14:40:00+08:00", "kind": "titleRemoved", "titleId": null, "title": "Old Atlas", "barcode": null, "patron": null }
                    ] }
                    """),
                body),
            body?.ToJsonString());
        Assert.Equal((2, 9), (koha.LastPage!.Number, koha.LastPage.Size));
        Assert.Empty(koha.LastQuery!.Events);
        Assert.Equal(
            (HistoryOrder.NewestFirst, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(8)), new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8))),
            (koha.LastQuery.Order, koha.LastQuery.Since, koha.LastQuery.Before));
    }

    [Fact]
    public async Task Rule_034_2_the_dates_are_days_in_the_time_zone_of_minioasis_time_zone()
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha, new Dictionary<string, string?> { ["MINIOASIS_TIME_ZONE"] = "Europe/London" });

        using var response = await PostAsync(factory, """{"events":["lostOrFound"],"order":"newestFirst","from":"2026-07-01","to":null,"page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([HistoryEventFilter.LostOrFound], koha.LastQuery!.Events);
        Assert.Equal((new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(1)), (DateTimeOffset?)null), (koha.LastQuery.Since, koha.LastQuery.Before));
    }

    [Fact]
    public async Task Part_035_3_reads_several_events_once_each_and_the_order_oldest_first()
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(
            factory,
            """{"events":["returned","checkedOut","returned"],"order":"oldestFirst","from":null,"to":null,"page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([HistoryEventFilter.CheckedOut, HistoryEventFilter.Returned], koha.LastQuery!.Events);
        Assert.Equal(HistoryOrder.OldestFirst, koha.LastQuery.Order);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "array", "[]", "application/json" },
        { "not JSON", "{", "application/json" },
        { "text/plain", """{"events":[],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "text/plain" },
        { "events missing", """{"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "events null", """{"events":null,"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "events a string", """{"events":"returned","order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "events holds a number", """{"events":["returned",1],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "events holds null", """{"events":[null],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "events holds a value not in the enum", """{"events":["returned","markedLost"],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        {
            "events holds nine values",
            """{"events":["checkedOut","returned","renewed","titleAdded","copyAdded","lostOrFound","copyRemoved","titleRemoved","returned"],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""",
            "application/json"
        },
        { "the old field event instead of events", """{"event":null,"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "order missing", """{"events":[],"from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "order null", """{"events":[],"order":null,"from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "order not in the enum", """{"events":[],"order":"newest","from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "order a number", """{"events":[],"order":1,"from":null,"to":null,"page":1,"pageSize":20}""", "application/json" },
        { "from missing", """{"events":[],"order":"newestFirst","to":null,"page":1,"pageSize":20}""", "application/json" },
        { "to missing", """{"events":[],"order":"newestFirst","from":null,"page":1,"pageSize":20}""", "application/json" },
        { "from not a date", """{"events":[],"order":"newestFirst","from":"2026-12-1","to":null,"page":1,"pageSize":20}""", "application/json" },
        { "to a date-time", """{"events":[],"order":"newestFirst","from":null,"to":"2026-12-13T00:00:00+08:00","page":1,"pageSize":20}""", "application/json" },
        { "page a string", """{"events":[],"order":"newestFirst","from":null,"to":null,"page":"1","pageSize":20}""", "application/json" },
        { "pageSize missing", """{"events":[],"order":"newestFirst","from":null,"to":null,"page":1}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SearchRoute) { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "history.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Rule_034_1_returns_400_invalid_page_without_calling_koha(int page, int pageSize)
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"events":[],"order":"newestFirst","from":null,"to":null,"page":{{page}},"pageSize":{{pageSize}}}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "history.invalid_page",
            "Invalid page",
            "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_034_2_returns_400_invalid_date_range_for_a_from_date_after_the_to_date_without_calling_koha()
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"events":["returned"],"order":"newestFirst","from":"2026-12-14","to":"2026-12-13","page":1,"pageSize":20}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "history.invalid_date_range",
            "Invalid dates",
            "The \"from\" date must not be after the \"to\" date.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Masks_each_koha_failure_of_the_log_or_of_a_record_read_and_logs_the_operation(ListOutcome outcome, HttpStatusCode status)
    {
        var logFails = new FakeHistoryGateway { Log = HistoryLogGatewayResult.Failed(outcome) };
        var patronsFail = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1, [new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Returned, PatronNumber: 51)]),
            Patrons = ListGatewayResult<HistoryPerson>.Failed(outcome),
        };
        await using var log = HostWith(logFails);
        await using var patrons = HostWith(patronsFail);

        foreach (var factory in new[] { log, patrons })
        {
            using var response = await PostAsync(factory, """{"events":[],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""");

            await ProblemAssert.IsMaskedAsync(response, status);
            Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("history.search", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Part_034_3_logs_no_patron_name_or_card_number()
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1, [new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Returned, PatronNumber: 51)]),
            Patrons = ListGatewayResult<HistoryPerson>.Listed([new HistoryPerson(51, "9871", "Zhi Hao", "Wang")]),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"events":[],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(
            factory.Logs.Entries,
            entry => entry.Message.Contains("9871", StringComparison.Ordinal) || entry.Message.Contains("Wang", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeHistoryGateway();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"events":[],"order":"newestFirst","from":null,"to":null,"page":1,"pageSize":20}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    private static ApiTestHostFactory HostWith(FakeHistoryGateway koha, IReadOnlyDictionary<string, string?>? settings = null) =>
        new(
            services =>
            {
                services.RemoveAll<IHistoryGateway>();
                services.AddSingleton<IHistoryGateway>(koha);
            },
            settings);

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body) =>
        factory.CreateStaffClient().PostAsync(SearchRoute, new StringContent(body, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
}
