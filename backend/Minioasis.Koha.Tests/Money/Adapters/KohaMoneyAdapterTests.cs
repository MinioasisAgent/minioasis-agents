using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.History.TestDoubles;
using Minioasis.Koha.Tests.Money.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Money.Adapters;

/// <summary>The reads of the page "Money" (brief 061, rules 7 and 8, and part 3).</summary>
public sealed class KohaMoneyAdapterTests
{
    private const string Movements = """{ "info": { "-regexp": "[^[:alnum:]_](DEPOSIT|FROM_DEPOSIT)[^[:alnum:]_]" } }""";

    private const string AllTypes =
        "[^[:alnum:]_](DEPOSIT|DEPOSIT_OUT|DONATION|DEPOSIT_KEPT|PAYMENT_REVERSED|WAIVER_REVERSED|PAYMENT|WRITEOFF|FROM_DEPOSIT|DEPOSIT_OPENING|OUT_REVERSED|DONATION_REVERSED|KEPT_REVERSED)[^[:alnum:]_]";

    private static readonly DateTimeOffset Since = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(8));
    private static readonly DateTimeOffset Before = new(2027, 1, 2, 0, 0, 0, TimeSpan.FromHours(8));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_7_and_8_ask_for_every_type_in_the_period_and_for_the_deposit_movements_from_the_first_one()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        Assert.Empty(await Gateway(host).ReadEntriesAsync(Since, Before, Token));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Get, "/api/v1/action_logs"), (request.Method, request.Uri.AbsolutePath));
        Assert.Equal(("+action_id", "1", "3000"), (Parameter(request, "_order_by"), Parameter(request, "_page"), Parameter(request, "_per_page")));
        AssertQuery(
            request,
            $$"""
            { "-and": [
              { "module": "FINES", "action": "CREATE", "action_id": { ">": 0 } },
              { "-or": [ { "info": { "-regexp": "{{AllTypes}}" }, "timestamp": { ">=": "2027-01-01T00:00:00+08:00" } }, {{Movements}} ] },
              { "timestamp": { "<": "2027-01-02T00:00:00+08:00" } } ] }
            """);
    }

    [Fact]
    public async Task Rule_8_asks_only_for_the_deposit_movements_for_the_deposits_held()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        Assert.Empty(await Gateway(host).ReadDepositMovementsAsync(Before, Token));
        Assert.Empty(await Gateway(host).ReadDepositMovementsAsync(null, Token));

        AssertQuery(
            host.Api.Requests[0],
            $$"""{ "-and": [ { "module": "FINES", "action": "CREATE", "action_id": { ">": 0 } }, {{Movements}}, { "timestamp": { "<": "2027-01-02T00:00:00+08:00" } } ] }""");
        AssertQuery(host.Api.Requests[1], $$"""{ "-and": [ { "module": "FINES", "action": "CREATE", "action_id": { ">": 0 } }, {{Movements}} ] }""");
    }

    [Fact]
    public async Task Without_a_period_every_type_is_asked_for_without_a_time()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await Gateway(host).ReadEntriesAsync(null, null, Token);

        AssertQuery(
            Assert.Single(host.Api.Requests),
            $$"""{ "-and": [ { "module": "FINES", "action": "CREATE", "action_id": { ">": 0 } }, { "-or": [ { "info": { "-regexp": "{{AllTypes}}" } }, {{Movements}} ] } ] }""");
    }

    [Fact]
    public async Task Rule_7_returns_the_entries_in_kohas_order_without_the_rows_of_another_type()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows(
            "3",
            KohaMoneyLog.Charge(11, "DEPOSIT", "'50.000000'", patron: 7),
            KohaMoneyLog.Charge(12, "OVERDUE", "4", note: "'paid with DEPOSIT '"),
            KohaMoneyLog.Credit(15, "PAYMENT", "'-50.5'", patron: 8))));

        Assert.Equal([("DEPOSIT", 50m, 7), ("PAYMENT", 50.5m, 8)], Read(await Gateway(host).ReadEntriesAsync(null, null, Token)));
    }

    /// <summary>
    /// Koha sends fewer rows than there are, because of the limit of the request or a lower limit of its own. The next
    /// request asks for the rows after the last one, until Koha counts no more.
    /// </summary>
    [Fact]
    public async Task Rule_7_no_page_limit_cuts_the_result()
    {
        var pages = new Queue<HttpResponseMessage>(
        [
            KohaActionLogs.Rows("3", KohaMoneyLog.Charge(11, "DEPOSIT", "1"), KohaMoneyLog.Charge(12, "DEPOSIT", "2")),
            KohaActionLogs.Rows("1", KohaMoneyLog.Charge(19, "DEPOSIT", "3")),
        ]);
        using var host = new KohaTestHost(api: Answer(pages.Dequeue));

        Assert.Equal([1m, 2m, 3m], (await Gateway(host).ReadDepositMovementsAsync(Before, Token)).Select(entry => entry.Amount));

        Assert.Equal(2, host.Api.Requests.Count);
        Assert.Equal("1", Parameter(host.Api.Requests[1], "_page"));
        AssertQuery(
            host.Api.Requests[1],
            $$"""{ "-and": [ { "module": "FINES", "action": "CREATE", "action_id": { ">": 12 } }, {{Movements}}, { "timestamp": { "<": "2027-01-02T00:00:00+08:00" } } ] }""");
    }

    public static TheoryData<string?, string> UnusableAnswers => new()
    {
        { null, "[]" },
        { "x", "[]" },
        { "1", "[]" },
        { "0", $"[{KohaMoneyLog.Charge(11, "DEPOSIT").ToJsonString()}]" },
        { "2", $"[{KohaMoneyLog.Charge(11, "DEPOSIT").ToJsonString()},{KohaMoneyLog.Charge(11, "DEPOSIT").ToJsonString()}]" },
        { "1", $"[{KohaMoneyLog.Charge(0, "DEPOSIT").ToJsonString()}]" },
        { "1", """[{"info":"x"}]""" },
        { "1", "[5]" },
        { "1", "{}" },
        { "1", "<html></html>" },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task An_answer_from_which_an_entry_could_be_missing_is_an_invalid_response(string? total, string json)
    {
        using var host = new KohaTestHost(api: Answer(() =>
        {
            var response = KohaResponses.Json(HttpStatusCode.OK, json);
            if (total is not null)
            {
                response.Headers.Add("X-Total-Count", total);
            }

            return response;
        }));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadEntriesAsync(Since, Before, Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_7_a_row_that_cannot_be_read_fails_the_read_and_only_its_number_is_logged()
    {
        const string note = "Mei Ling was in hospital";
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows(
            "2", KohaMoneyLog.Charge(11, "DEPOSIT"), KohaMoneyLog.Charge(40992, "DEPOSIT", "'x'", $"'{note}'"))));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadEntriesAsync(Since, Before, Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.DoesNotContain(note, failure.ToString(), StringComparison.Ordinal);
        Assert.Contains(host.Logs.Entries, entry => entry.AllText.Contains("40992", StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(note, entry.AllText, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task A_failure_of_koha_is_translated_also_when_it_comes_after_the_first_page(HttpStatusCode status, string code)
    {
        foreach (var firstPageFails in new[] { true, false })
        {
            var answers = new Queue<HttpResponseMessage>(firstPageFails ? [] : [KohaActionLogs.Rows("2", KohaMoneyLog.Charge(11, "DEPOSIT"))]);
            using var host = new KohaTestHost(api: Answer(() => answers.TryDequeue(out var page) ? page : KohaResponses.Json(status, """{"error":"x"}""")));

            Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadEntriesAsync(Since, Before, Token))).Failure.Code);
        }
    }

    [Fact]
    public async Task Part_3_reads_the_patrons_of_a_page_with_their_balance_in_one_request()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """
            [{"patron_id":7,"cardnumber":"1043","firstname":"Mei Ling","surname":"Tan","account_balance":12.5},
             {"patron_id":9,"cardnumber":null,"firstname":null,"surname":"Lim","account_balance":-3},
             {"patron_id":11,"cardnumber":"1045","firstname":"","surname":"Ng","account_balance":null}]
            """)));

        var people = await Gateway(host).ReadPatronsAsync([7, 9, 11, 12], Token);

        Assert.Equal(
            [(7, "1043", "Mei Ling Tan", 12.5m), (9, null, "Lim", -3m), (11, "1045", "Ng", 0m)],
            people.Select(person => (person.Patron.Number, person.Patron.CardNumber, person.Patron.Name, person.Balance)));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(("1", "4"), (Parameter(request, "_page"), Parameter(request, "_per_page")));
        Assert.Equal(["account_balance"], request.Headers.GetValues("x-koha-embed"));
        AssertQuery(request, """{ "me.patron_id": [7, 9, 11, 12] }""");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[5]")]
    [InlineData("""[{"cardnumber":"1043","account_balance":0}]""")]
    [InlineData("""[{"patron_id":"7","account_balance":0}]""")]
    [InlineData("""[{"patron_id":7,"surname":"Tan"}]""")]
    [InlineData("""[{"patron_id":7,"surname":"Tan","account_balance":"0"}]""")]
    public async Task A_list_of_patrons_that_cannot_be_used_is_an_invalid_response_and_no_name_is_logged(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadPatronsAsync([7], Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("Tan", entry.AllText, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Koha_that_cannot_be_reached_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(
            KohaErrorDefinitions.Unavailable,
            (await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadEntriesAsync(Since, Before, Token))).Failure);
        Assert.Same(
            KohaErrorDefinitions.Unavailable,
            (await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadPatronsAsync([7], Token))).Failure);
    }

    private static IEnumerable<(string Type, decimal Amount, int Patron)> Read(IReadOnlyList<LoggedMoneyEntry> entries)
    {
        Assert.All(entries, entry => Assert.Equal(DateTimeOffset.Parse(KohaMoneyLog.At, CultureInfo.InvariantCulture), entry.At));
        return entries.Select(entry => (entry.Type, entry.Amount, entry.PatronNumber));
    }

    private static IMoneyGateway Gateway(KohaTestHost host) => host.Resolve<IMoneyGateway>();

    private static string? Parameter(RecordedRequest request, string name) => System.Web.HttpUtility.ParseQueryString(request.Uri.Query)[name];

    private static void AssertQuery(RecordedRequest request, string expected) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(Parameter(request, "q")!)), Parameter(request, "q"));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());
}
