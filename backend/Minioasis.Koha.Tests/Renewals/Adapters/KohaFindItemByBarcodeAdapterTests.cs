using Microsoft.Extensions.Logging;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Shared.Errors;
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

        var itemId = await FindAsync(host, "MO 0001+&");

        Assert.Equal(232, itemId?.Value);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal("?external_id=MO%200001%2B%26&_match=exact", request.Uri.Query);
    }

    [Fact]
    public async Task Rule_021_3_a_barcode_that_no_item_has_is_not_found_without_a_warning()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaLoans.Items()));

        Assert.Null(await FindAsync(host, "MO-9999"));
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

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-0001"));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_021_11_each_failed_answer_is_translated_as_in_brief_001_and_logged_with_its_status(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-0001"));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logs_no_barcode()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-DISTINCT-77"));

        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("MO-DISTINCT-77", logs, StringComparison.Ordinal);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ItemId?> FindAsync(KohaTestHost host, string barcode) =>
        host.Resolve<IFindItemByBarcodeGateway>()
            .FindItemByBarcodeAsync(KohaLoans.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
