using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Loans.Adapters;

public sealed class KohaGetRenewalsAllowedAdapterTests
{
    /// <summary>The answer of the test Koha in effective mode (26.11, 2026-12-11), with the value <paramref name="value"/>.</summary>
    private static string Effective(string value) =>
        $$"""[{"context":{"item_type_id":"*","library_id":"*","patron_category_id":"*"},"renewalsallowed":{{value}}}]""";

    [Fact]
    public async Task Rule_021_10_reads_the_effective_rule_of_the_patrons_category()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, Effective("\"10\"")));

        var result = await ReadAsync(host, "M 3&");

        Assert.True(result.IsRead);
        Assert.Equal(10, result.RenewalsAllowed);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/circulation_rules", request.Uri.AbsolutePath);
        Assert.Equal("?patron_category_id=M%203%26&rules=renewalsallowed", request.Uri.Query);
        Assert.Null(request.Body);
    }

    [Theory]
    [InlineData("\"0\"", 0)]
    [InlineData("\"2\"", 2)]
    [InlineData("\"999999999\"", 999_999_999)]
    [InlineData("3", 3)]
    [InlineData("3.0", 3)]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("\"abc\"", null)]
    [InlineData("\"1.5\"", null)]
    [InlineData("\"-1\"", null)]
    [InlineData("\"1000000000\"", null)]
    [InlineData("1.5", null)]
    [InlineData("-1", null)]
    public async Task Rule_021_10_the_value_is_the_number_only_when_it_is_a_usable_whole_number_by_brief_004(string value, int? expected)
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, Effective(value)));

        var result = await ReadAsync(host, "M3");

        Assert.True(result.IsRead);
        Assert.Equal(expected, result.RenewalsAllowed);
    }

    [Fact]
    public async Task Rule_021_10_an_entry_without_the_rule_has_no_number()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, """[{"context":{"patron_category_id":"*"}}]"""));

        var result = await ReadAsync(host, "M3");

        Assert.True(result.IsRead);
        Assert.Null(result.RenewalsAllowed);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("[1]")]
    [InlineData("""[{"renewalsallowed":"2"},{"renewalsallowed":"3"}]""")]
    [InlineData("<html>")]
    public async Task An_answer_that_is_not_one_entry_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, json));

        var result = await ReadAsync(host, "M3");

        Assert.Equal(GetRenewalsAllowedOutcome.InvalidResponse, result.Outcome);
        Assert.Null(result.RenewalsAllowed);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, GetRenewalsAllowedOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, GetRenewalsAllowedOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, GetRenewalsAllowedOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, GetRenewalsAllowedOutcome.InvalidResponse)]
    public async Task Rule_021_11_each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, GetRenewalsAllowedOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(status, """{"error":"Something went wrong"}"""));

        var result = await ReadAsync(host, "M3");

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task Rule_021_11_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ReadAsync(host, "M3");

        Assert.Equal(GetRenewalsAllowedOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_021_11_the_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, Effective("\"2\""));
        });

        var pending = host.Resolve<IGetRenewalsAllowedGateway>().GetRenewalsAllowedAsync("M3", CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count >= 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(GetRenewalsAllowedOutcome.Unavailable, result.Outcome);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(HttpStatusCode status, string json) =>
        (_, _) => Task.FromResult(KohaResponses.Json(status, json));

    private static Task<GetRenewalsAllowedGatewayResult> ReadAsync(KohaTestHost host, string patronTypeCode) =>
        host.Resolve<IGetRenewalsAllowedGateway>()
            .GetRenewalsAllowedAsync(patronTypeCode, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
