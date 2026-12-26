using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using System.Web;
using Xunit;

namespace Minioasis.Koha.Tests.LostLoans.Adapters;

/// <summary>
/// The Koha requests of marking a loan lost (brief 039, part 3). Patron 42 has the loan 5232 of item 232, whose title
/// is 1232.
/// </summary>
public sealed class KohaLostLoanAdapterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_039_4_reads_every_hold_of_the_title_with_its_status_and_whether_it_is_suspended()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"hold_id":1,"status":null,"suspended":false},{"hold_id":2,"status":"W","suspended":false},{"hold_id":3,"status":null,"suspended":true}]""")));

        var holds = await Gateway(host).ListTitleHoldsAsync(KohaTitles.Id(1232), Token);

        Assert.Equal([new TitleHold(null, false), new TitleHold("W", false), new TitleHold(null, true)], holds);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Get, "https://koha.test/api/v1/holds?biblio_id=1232&_match=exact&_per_page=-1"), (request.Method, request.Uri.AbsoluteUri));
        Assert.Null(request.Body);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string> UnusableHolds => new()
    {
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), "koha.unavailable" },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error_code":"not_found"}"""), "koha.invalid_response" },
        { "object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "without suspended", () => KohaResponses.Json(HttpStatusCode.OK, """[{"status":null}]"""), "koha.invalid_response" },
        { "suspended text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"status":null,"suspended":"0"}]"""), "koha.invalid_response" },
        { "without status", () => KohaResponses.Json(HttpStatusCode.OK, """[{"suspended":false}]"""), "koha.invalid_response" },
        { "status number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"status":1,"suspended":false}]"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(UnusableHolds))]
    public async Task Rule_039_4_an_answer_that_cannot_be_read_is_a_failure_so_that_no_hold_is_left_out(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListTitleHoldsAsync(KohaTitles.Id(1232), Token));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Rule_039_5_reads_the_patrons_lost_charges_of_the_loan_with_a_url_encoded_filter()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"account_line_id":881,"type":"LOST","amount":91.8,"amount_outstanding":0,"checkout_id":5232}]""")));

        var charges = await Gateway(host).ListLostChargesAsync(KohaLoans.Patron(42), Loan(5232), Token);

        Assert.Equal([881], charges);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons/42/account/debits", request.Uri.AbsolutePath);
        Assert.Contains("q=%7B%22type%22%3A%22LOST%22%2C%22checkout_id%22%3A5232%7D", request.Uri.AbsoluteUri, StringComparison.Ordinal);
        var query = HttpUtility.ParseQueryString(request.Uri.Query);
        Assert.Equal("""{"type":"LOST","checkout_id":5232}""", query["q"]);
        Assert.Equal("-1", query["_per_page"]);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string> UnusableCharges => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "without account_line_id", () => KohaResponses.Json(HttpStatusCode.OK, """[{"type":"LOST"}]"""), "koha.invalid_response" },
        { "account_line_id text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"account_line_id":"881"}]"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(UnusableCharges))]
    public async Task Rule_039_5_a_read_of_the_charges_that_cannot_be_used_is_a_failure(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).ListLostChargesAsync(KohaLoans.Patron(42), Loan(5232), Token));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Write_a_posts_exactly_the_lost_debit_of_the_loan_once()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, """{"account_line_id":881}""")));

        await Gateway(host).AddLostChargeAsync(KohaLoans.Patron(42), Loan(5232), KohaTitles.CopyId(232), 91.8m, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/debits"), (request.Method, request.Uri.AbsoluteUri));
        AssertBody("""{"type":"LOST","amount":91.8,"item_id":232,"checkout_id":5232,"library_id":"MAIN"}""", request);
    }

    [Fact]
    public async Task Write_b_posts_exactly_the_return_of_the_copy_once_without_exempting_the_fine()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """{"checkout_id":5232}""")));

        await Gateway(host).ReturnCopyAsync(KohaTitles.CopyId(232), Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/checkins"), (request.Method, request.Uri.AbsoluteUri));
        AssertBody("""{"item_id":232,"library_id":"MAIN"}""", request);
    }

    [Fact]
    public async Task Write_c_puts_only_the_lost_status_1_once_as_brief_031_does()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(232, 1232, "MO-0001", null)));

        await Gateway(host).MarkCopyLostAsync(KohaTitles.Id(1232), KohaTitles.CopyId(232), Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Put, "https://koha.test/api/v1/biblios/1232/items/232"), (request.Method, request.Uri.AbsoluteUri));
        AssertBody("""{"lost_status":1}""", request);
    }

    /// <summary>Each write, with a status that is its neighbour's success, so that each write accepts only its own.</summary>
    public static TheoryData<string, HttpStatusCode, string> RefusedWrites => new()
    {
        { "A", HttpStatusCode.OK, "koha.invalid_response" },
        { "A", HttpStatusCode.BadRequest, "koha.invalid_response" },
        { "A", HttpStatusCode.NotFound, "koha.invalid_response" },
        { "A", HttpStatusCode.InternalServerError, "koha.unavailable" },
        { "B", HttpStatusCode.Created, "koha.invalid_response" },
        { "B", HttpStatusCode.PreconditionFailed, "koha.invalid_response" },
        { "B", HttpStatusCode.Forbidden, "koha.authentication_failed" },
        { "B", HttpStatusCode.NotFound, "koha.invalid_response" },
        { "B", HttpStatusCode.ServiceUnavailable, "koha.unavailable" },
        { "C", HttpStatusCode.Created, "koha.invalid_response" },
        { "C", HttpStatusCode.NotFound, "koha.invalid_response" },
        { "C", HttpStatusCode.InternalServerError, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(RefusedWrites))]
    public async Task Rule_039_5_any_answer_to_a_write_other_than_its_success_is_a_failure_and_the_write_is_sent_once(
        string write,
        HttpStatusCode status,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x","error_code":"x"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => WriteAsync(host, write));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("C")]
    public async Task Rule_039_5_a_connection_failure_at_a_write_is_unavailable_and_the_write_is_not_sent_again(string write)
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => WriteAsync(host, write));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("C")]
    public async Task Rule_039_5_the_deadline_expiring_at_a_write_is_unavailable_and_the_write_is_not_sent_again(string write)
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.OK);
        });

        var pending = WriteAsync(host, write, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Token));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static Task WriteAsync(KohaTestHost host, string write, CancellationToken? token = null)
    {
        var gateway = Gateway(host);
        var cancellation = token ?? Token;
        return (write switch
        {
            "A" => gateway.AddLostChargeAsync(KohaLoans.Patron(42), Loan(5232), KohaTitles.CopyId(232), 91.8m, cancellation),
            "B" => gateway.ReturnCopyAsync(KohaTitles.CopyId(232), cancellation),
            "C" => gateway.MarkCopyLostAsync(KohaTitles.Id(1232), KohaTitles.CopyId(232), cancellation),
            _ => throw new ArgumentOutOfRangeException(nameof(write)),
        }).WaitAsync(Wait.Limit, Token);
    }

    private static void AssertBody(string expected, RecordedRequest request)
    {
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), body), body?.ToJsonString());
    }

    private static ILostLoanGateway Gateway(KohaTestHost host) => host.Resolve<ILostLoanGateway>();

    private static LoanId Loan(int value) => LoanId.TryCreate(value, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(value));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());
}
