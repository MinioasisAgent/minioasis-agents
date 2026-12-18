using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Items.Adapters;

public sealed class KohaGetItemAdapterTests
{
    [Fact]
    public async Task Returns_the_identifiers_barcode_and_call_number_of_an_existing_item()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(12, 7, "BC-0001", "QA 76.73")));

        var item = await GetItemAsync(host, 12);

        Assert.NotNull(item);
        Assert.Equal("12", item.Id);
        Assert.Equal("7", item.BibliographicRecordId);
        Assert.Equal("BC-0001", item.Barcode);
        Assert.Equal("QA 76.73", item.CallNumber);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/items/12"), request.Uri);
    }

    [Fact]
    public async Task Returns_null_for_a_missing_barcode_and_call_number()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(12, 7, null, null)));

        var item = await GetItemAsync(host, 12);

        Assert.NotNull(item);
        Assert.Null(item.Barcode);
        Assert.Null(item.CallNumber);
    }

    [Fact]
    public async Task Returns_null_for_a_barcode_and_call_number_that_koha_leaves_out()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """{"item_id":12,"biblio_id":7}""")));

        var item = await GetItemAsync(host, 12);

        Assert.NotNull(item);
        Assert.Null(item.Barcode);
        Assert.Null(item.CallNumber);
    }

    [Fact]
    public async Task Reads_the_item_the_same_way_when_the_culture_is_not_English()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(1234567, 7654321, "BC-1", "QA 76")));
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = NonEnglishCulture();

            var item = await GetItemAsync(host, 1234567);

            Assert.NotNull(item);
            Assert.Equal("1234567", item.Id);
            Assert.Equal("7654321", item.BibliographicRecordId);
            Assert.Equal(new Uri("https://koha.test/api/v1/items/1234567"), Assert.Single(host.Api.Requests).Uri);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task Reports_a_404_with_the_error_code_not_found_as_not_found()
    {
        using var host = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));

        Assert.Null(await GetItemAsync(host, 12));
    }

    /// <summary>The answers that the read cannot use: one status of the shared translation, and each answer that only this read judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable" },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html><body>Page not found</body></html>", "text/html; charset=UTF-8"), "koha.invalid_response" },
        { "404 other error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Biblio not found","error_code":"biblio_not_found"}"""), "koha.invalid_response" },
        { "404 without error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), "koha.invalid_response" },
        { "404 empty", () => KohaResponses.Status(HttpStatusCode.NotFound), "koha.invalid_response" },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), "koha.invalid_response" },
        { "200 truncated JSON", () => KohaResponses.Json(HttpStatusCode.OK, """{"item_id":12,"biblio_id":"""), "koha.invalid_response" },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), "koha.invalid_response" },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), "koha.invalid_response" },
        { "200 wrong field type", () => KohaResponses.Json(HttpStatusCode.OK, """{"item_id":"twelve","biblio_id":7}"""), "koha.invalid_response" },
        { "200 item_id 0", () => KohaResponses.Item(0, 7, "BC-1", "QA 76"), "koha.invalid_response" },
        { "200 item_id negative", () => KohaResponses.Item(-12, 7, "BC-1", "QA 76"), "koha.invalid_response" },
        { "200 biblio_id 0", () => KohaResponses.Item(12, 0, "BC-1", "QA 76"), "koha.invalid_response" },
        { "200 biblio_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"item_id":12,"external_id":"BC-1"}"""), "koha.invalid_response" },
        { "200 item_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"biblio_id":7,"external_id":"BC-1"}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Translates_each_answer_that_cannot_be_used_into_its_failure(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => GetItemAsync(host, 12));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Theory]
    [InlineData("https://koha.test")]
    [InlineData("https://koha.test/")]
    public async Task Sends_the_requests_to_the_base_url_with_api_v1_added_after_one_slash(string baseUrl)
    {
        using var host = new KohaTestHost(baseUrl: baseUrl);

        await GetItemAsync(host, 12);

        Assert.Equal(new Uri("https://koha.test/api/v1/oauth/token"), Assert.Single(host.OAuth.Requests).Uri);
        Assert.Equal(new Uri("https://koha.test/api/v1/items/12"), Assert.Single(host.Api.Requests).Uri);
    }

    [Fact]
    public async Task Sends_the_requests_to_a_loopback_base_url_with_its_port()
    {
        using var host = new KohaTestHost(baseUrl: "http://localhost:8081");

        await GetItemAsync(host, 12);

        Assert.Equal("http://localhost:8081/api/v1/oauth/token", Assert.Single(host.OAuth.Requests).Uri.AbsoluteUri);
        Assert.Equal("http://localhost:8081/api/v1/items/12", Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<GetItemResponse?> GetItemAsync(KohaTestHost host, int id) =>
        GetItemTaskAsync(host, id, TestContext.Current.CancellationToken).WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<GetItemResponse?> GetItemTaskAsync(KohaTestHost host, int id, CancellationToken cancellationToken)
    {
        Assert.True(ItemId.TryCreate(id.ToString(CultureInfo.InvariantCulture), out var itemId));
        return host.CreateGateway().GetItemAsync(itemId, cancellationToken);
    }

    private static CultureInfo NonEnglishCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NegativeSign = "~";
        culture.DateTimeFormat.DateSeparator = ".";
        return culture;
    }
}
