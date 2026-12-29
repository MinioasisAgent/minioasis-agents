using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary>The read of Koha of brief 059, part 3, rules 2 and 3.</summary>
public sealed class KohaFindTitleByBarcodeAdapterTests
{
    [Theory]
    [InlineData("The Little Prince")]
    [InlineData(null)]
    public async Task Rules_059_2_and_3_finds_the_title_of_the_item_by_its_exact_barcode(string? name)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaLoans.Items(KohaLoans.Item(itemId: 232, biblioId: 12, title: name))));

        var title = await FindAsync(host, "MO/0001+&");

        Assert.Equal((12, name), (title?.Id.Value, title?.Title));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal("?external_id=MO%2F0001%2B%26&_match=exact", request.Uri.Query);
        Assert.Equal(["biblio"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Rule_059_2_a_barcode_that_no_item_has_is_not_found_without_a_warning()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaLoans.Items()));

        Assert.Null(await FindAsync(host, "3000"));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("""[{"item_id":232}]""")]
    [InlineData("""[{"item_id":232,"biblio_id":null,"biblio":null}]""")]
    [InlineData("""[{"item_id":232,"biblio_id":0,"biblio":{"biblio_id":0,"title":"The Little Prince"}}]""")]
    [InlineData("""{"error":"Something went wrong"}""")]
    public async Task Rule_059_3_an_item_without_a_positive_biblio_id_or_another_answer_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-0001"));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task A_failure_of_koha_is_reported_as_unavailable_and_no_log_line_holds_the_barcode()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-DISTINCT-77"));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("MO-DISTINCT-77", logs, StringComparison.Ordinal);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<TitleOfCopy?> FindAsync(KohaTestHost host, string barcode) =>
        host.Resolve<IFindTitleByBarcodeGateway>()
            .FindTitleByBarcodeAsync(KohaLoans.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
