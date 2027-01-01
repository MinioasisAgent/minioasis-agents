using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Money.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.History.Models;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Money.UseCases;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Money.Endpoints;

/// <summary>
/// <c>searchMoney</c> and <c>searchDepositsHeld</c> through the real endpoints, mappers, and use cases, with only the
/// gateway replaced (brief 061, part 3; TS-005).
/// </summary>
public sealed class MoneyEndpointsTests
{
    private const string MoneyRoute = "/api/v1/money/search";
    private const string DepositsRoute = "/api/v1/money/deposits/search";
    private const string MoneyBody = """{"from":"2027-01-01","to":"2027-01-01","page":1,"pageSize":20}""";
    private const string DepositsBody = """{"on":"2027-01-01","page":1,"pageSize":20}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_money_answers_200_in_the_shape_of_the_contract_and_logs_no_name()
    {
        var koha = Koha();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, MoneyRoute, MoneyBody);

        await AssertJsonAsync(response, """
            { "totals": { "received": 50, "handedBack": 20.5, "cash": 29.5, "donated": 0, "kept": 0, "waived": 0, "depositsHeld": 50 },
              "total": 3,
              "entries": [
                { "at": "2027-01-01T15:02:11+08:00", "kind": "deposit_handed_back", "amount": 20.5, "cash": -20.5, "deposit": 0,
                  "patron": { "id": "52", "cardNumber": null, "name": null } },
                { "at": "2027-01-01T14:40:01+08:00", "kind": "payment", "amount": 50, "cash": 50, "deposit": 0,
                  "patron": { "id": "51", "cardNumber": "123", "name": "Mei Ling Tan" } },
                { "at": "2027-01-01T14:40:00+08:00", "kind": "deposit_collected", "amount": 50, "cash": 0, "deposit": 50,
                  "patron": { "id": "51", "cardNumber": "123", "name": "Mei Ling Tan" } } ] }
            """);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Message.Contains("Tan", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Search_deposits_held_answers_200_in_the_shape_of_the_contract()
    {
        var koha = Koha();
        koha.Log = [.. koha.Log, Entry("2027-01-01T15:02:12+08:00", "FROM_DEPOSIT", 20.5m, 52)];
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, DepositsRoute, DepositsBody);

        await AssertJsonAsync(response, """
            { "total": 2, "deposits": [
                { "patron": { "id": "51", "cardNumber": "123", "name": "Mei Ling Tan" }, "held": 50, "owes": 12.5 },
                { "patron": { "id": "52", "cardNumber": null, "name": null }, "held": -20.5, "owes": null } ] }
            """);
    }

    [Fact]
    public async Task Rule_8_the_dates_are_days_in_the_time_zone_of_minioasis_time_zone()
    {
        var koha = new FakeMoneyGateway();
        await using var factory = HostWith(koha, new Dictionary<string, string?> { ["MINIOASIS_TIME_ZONE"] = "Europe/London" });

        using var money = await PostAsync(factory, MoneyRoute, """{"from":"2026-07-01","to":"2026-10-25","page":1,"pageSize":20}""");

        // The clocks of London go back on 25 October, so this day ends at another offset than July.
        Assert.Equal(HttpStatusCode.OK, money.StatusCode);
        Assert.Equal(
            (new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(1)), new DateTimeOffset(2026, 10, 26, 0, 0, 0, TimeSpan.Zero)),
            (koha.Since, koha.Before));

        using var deposits = await PostAsync(factory, DepositsRoute, """{"on":"2026-07-01","page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, deposits.StatusCode);
        Assert.Equal(new DateTimeOffset(2026, 7, 2, 0, 0, 0, TimeSpan.FromHours(1)), koha.Before);
    }

    [Theory]
    [InlineData(MoneyRoute, """{"from":"2027-01-01","page":1,"pageSize":20}""")]
    [InlineData(MoneyRoute, """{"from":null,"to":"2027-01-01","page":1,"pageSize":20}""")]
    [InlineData(MoneyRoute, """{"from":"2027-1-1","to":"2027-01-01","page":1,"pageSize":20}""")]
    [InlineData(MoneyRoute, """{"from":"2027-01-01","to":"2027-01-01","pageSize":20}""")]
    [InlineData(MoneyRoute, """{"from":"2027-01-01","to":"2027-01-01","page":"1","pageSize":20}""")]
    [InlineData(MoneyRoute, """{"from":"2027-01-01","to":"2027-01-01","page":1,"pageSize":20,"other":1}""")]
    [InlineData(DepositsRoute, """{"page":1,"pageSize":20}""")]
    [InlineData(DepositsRoute, """{"on":"2027-02-30","page":1,"pageSize":20}""")]
    [InlineData(DepositsRoute, """{"on":"2027-01-01","page":1}""")]
    [InlineData(DepositsRoute, """{"on":"2027-01-01","page":1,"pageSize":20,"other":1}""")]
    public async Task An_invalid_body_answers_400_without_calling_koha(string route, string body)
    {
        var koha = Koha();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, route, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task A_bad_page_and_dates_in_the_wrong_order_answer_400_with_their_own_codes()
    {
        var koha = Koha();
        await using var factory = HostWith(koha);

        foreach (var (route, body) in new[] { (MoneyRoute, MoneyBody), (DepositsRoute, DepositsBody) })
        {
            using var page = await PostAsync(factory, route, body.Replace("20}", "101}", StringComparison.Ordinal));
            await ProblemAssert.HasShapeAsync(
                page,
                HttpStatusCode.BadRequest,
                "money.invalid_page",
                "Invalid page",
                "The page must be at least 1, and the page size from 1 to 100.");
        }

        using var range = await PostAsync(factory, MoneyRoute, """{"from":"2027-01-02","to":"2027-01-01","page":1,"pageSize":20}""");
        await ProblemAssert.HasShapeAsync(
            range,
            HttpStatusCode.BadRequest,
            "money.invalid_date_range",
            "Invalid dates",
            "The \"from\" date must not be after the \"to\" date.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData(MoneyRoute, MoneyBody)]
    [InlineData(DepositsRoute, DepositsBody)]
    public async Task A_failure_of_koha_is_masked_and_a_request_without_staff_sign_in_is_refused(string route, string body)
    {
        var koha = Koha();
        koha.Failure = KohaFailure.Unavailable();
        await using var factory = HostWith(koha);

        using var failed = await PostAsync(factory, route, body);
        var calls = koha.Calls;
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var anonymous = await factory.CreateClient().PostAsync(route, content, Token);

        await ProblemAssert.IsMaskedAsync(failed, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(calls, koha.Calls);
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SearchMoneyUseCase>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SearchDepositsHeldUseCase>());
        Assert.Equal("KohaMoneyAdapter", scope.ServiceProvider.GetRequiredService<IMoneyGateway>().GetType().Name);
    }

    private static LoggedMoneyEntry Entry(string at, string type, decimal amount, int patron) =>
        new(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture), type, amount, patron);

    private static FakeMoneyGateway Koha() => new()
    {
        Log =
        [
            Entry("2027-01-01T14:40:00+08:00", "DEPOSIT", 50m, 51),
            Entry("2027-01-01T14:40:01+08:00", "PAYMENT", 50m, 51),
            Entry("2027-01-01T15:02:11+08:00", "DEPOSIT_OUT", 20.5m, 52),
        ],
        Patrons = [new MoneyPerson(new HistoryPerson(51, "123", "Mei Ling", "Tan"), 12.5m)],
    };

    private static async Task AssertJsonAsync(HttpResponseMessage response, string expected)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), body), body?.ToJsonString());
    }

    private static ApiTestHostFactory HostWith(FakeMoneyGateway koha, IReadOnlyDictionary<string, string?>? settings = null) =>
        new(
            services =>
            {
                services.RemoveAll<IMoneyGateway>();
                services.AddSingleton<IMoneyGateway>(koha);
            },
            settings);

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string route, string body) =>
        factory.CreateStaffClient().PostAsync(route, new StringContent(body, Encoding.UTF8, "application/json"), Token);
}
