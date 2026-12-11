using Microsoft.Extensions.Logging;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Renewals.Adapters;

public sealed class KohaFindItemByBarcodeAdapterTests
{
    [Fact]
    public async Task Rule_021_3_finds_the_item_by_its_exact_barcode()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaLoans.Items(KohaLoans.Item(232))));

        var result = await FindAsync(host, "MO 0001+&");

        Assert.True(result.IsFound);
        Assert.Equal(232, result.ItemId.Value);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal("?external_id=MO%200001%2B%26&_match=exact", request.Uri.Query);
    }

    [Fact]
    public async Task Rule_021_3_a_barcode_that_no_item_has_is_not_found_without_a_warning()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaLoans.Items()));

        var result = await FindAsync(host, "MO-9999");

        Assert.Equal(FindItemByBarcodeOutcome.NotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("""[{"item_id":232},{"item_id":233}]""")]
    [InlineData("{}")]
    [InlineData("<html>")]
    [InlineData("""[{"item_id":0}]""")]
    public async Task An_answer_that_cannot_be_used_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await FindAsync(host, "MO-0001");

        Assert.Equal(FindItemByBarcodeOutcome.InvalidResponse, result.Outcome);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, FindItemByBarcodeOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, FindItemByBarcodeOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, FindItemByBarcodeOutcome.InvalidResponse)]
    public async Task Rule_021_11_each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, FindItemByBarcodeOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await FindAsync(host, "MO-0001");

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task Rule_021_11_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await FindAsync(host, "MO-0001");

        Assert.Equal(FindItemByBarcodeOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_021_11_the_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaLoans.Items();
        });

        var pending = host.Resolve<IFindItemByBarcodeGateway>().FindItemByBarcodeAsync(KohaLoans.Barcode("MO-0001"), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count >= 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(FindItemByBarcodeOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Logs_no_barcode()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        await FindAsync(host, "MO-DISTINCT-77");

        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("MO-DISTINCT-77", logs, StringComparison.Ordinal);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<FindItemByBarcodeGatewayResult> FindAsync(KohaTestHost host, string barcode) =>
        host.Resolve<IFindItemByBarcodeGateway>()
            .FindItemByBarcodeAsync(KohaLoans.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
