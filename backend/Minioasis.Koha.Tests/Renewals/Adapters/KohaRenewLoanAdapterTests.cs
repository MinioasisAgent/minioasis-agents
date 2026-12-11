using Microsoft.Extensions.Logging;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Koha.Tests.Renewals.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Renewals.Adapters;

public sealed class KohaRenewLoanAdapterTests
{
    [Fact]
    public async Task Rule_021_7_sends_one_renewal_without_a_body_a_seen_parameter_or_an_override()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaRenewals.Renewed()));

        await RenewAsync(host, 215);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/checkouts/215/renewal"), request.Uri);
        Assert.Null(request.Body);
        Assert.Null(request.MediaType);
        Assert.False(request.Headers.Contains("x-koha-override"));
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    [Fact]
    public async Task Rule_021_8_reads_the_new_due_date_at_kohas_offset_and_the_renewal_count()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaRenewals.Renewed("2027-01-08T23:59:00+08:00", renewals: 2)));

        var result = await RenewAsync(host, 215);

        Assert.True(result.IsRenewed);
        Assert.Equal(DateTimeOffset.Parse("2027-01-08T23:59:00+08:00", CultureInfo.InvariantCulture), result.Loan.DueAt);
        Assert.Equal(TimeSpan.FromHours(8), result.Loan.DueAt.Offset);
        Assert.Equal(2, result.Loan.Renewals);
    }

    [Fact]
    public async Task Rule_021_5_a_404_not_found_is_a_loan_that_koha_no_longer_holds()
    {
        using var host = new KohaTestHost(api: Answer(KohaRenewals.CheckoutNotFound));

        var result = await RenewAsync(host, 215);

        Assert.Equal(RenewLoanOutcome.NotOnLoan, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("too_many", RenewLoanOutcome.LimitReached)]
    [InlineData("too_unseen", RenewLoanOutcome.LimitReached)]
    [InlineData("on_reserve", RenewLoanOutcome.Reserved)]
    [InlineData("recalled", RenewLoanOutcome.Reserved)]
    [InlineData("booked", RenewLoanOutcome.Reserved)]
    [InlineData("overdue", RenewLoanOutcome.Overdue)]
    [InlineData("restriction", RenewLoanOutcome.PatronBlocked)]
    [InlineData("too_much_owing", RenewLoanOutcome.PatronOwes)]
    [InlineData("too_soon", RenewLoanOutcome.TooSoon)]
    public async Task Rule_021_6_each_error_code_of_kohas_refusal_gives_the_outcome_of_its_row(string code, RenewLoanOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaRenewals.Refusal(code)));

        var result = await RenewAsync(host, 215);

        Assert.Equal(outcome, result.Outcome);
        Assert.Null(result.Reason);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("item_denied_renewal")]
    [InlineData("onsite_checkout")]
    [InlineData("auto_too_soon")]
    public async Task Rule_021_6_any_other_error_code_is_a_refusal_that_names_the_code(string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaRenewals.Refusal(code)));

        var result = await RenewAsync(host, 215);

        Assert.Equal(RenewLoanOutcome.Refused, result.Outcome);
        Assert.Equal(code, result.Reason);
    }

    [Theory]
    [InlineData("""{"error":"Authorization failure. Missing required permission(s).","required_permissions":{"circulate":"circulate_remaining_permissions"}}""")]
    [InlineData("""{"error":"Renewal not authorized","error_code":""}""")]
    [InlineData("""{"error":"Renewal not authorized","error_code":7}""")]
    [InlineData("<html>")]
    public async Task Rule_021_6_a_403_without_an_error_code_is_an_authentication_failure(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Forbidden, json)));

        var result = await RenewAsync(host, 215);

        Assert.Equal(RenewLoanOutcome.AuthenticationFailed, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    public static TheoryData<string, string> UnusableRenewals => new()
    {
        { "no due date", """{"checkout_id":215,"renewals_count":1}""" },
        { "due date without an offset", """{"checkout_id":215,"due_date":"2027-01-08T23:59:00","renewals_count":1}""" },
        { "no renewal count", """{"checkout_id":215,"due_date":"2027-01-08T23:59:00+08:00"}""" },
        { "renewal count null", """{"checkout_id":215,"due_date":"2027-01-08T23:59:00+08:00","renewals_count":null}""" },
        { "not an object", "[]" },
        { "not JSON", "<html>" },
    };

    [Theory]
    [MemberData(nameof(UnusableRenewals))]
    public async Task A_201_that_cannot_be_read_is_an_invalid_response_that_says_the_loan_is_renewed(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, json)));

        var result = await RenewAsync(host, 215);

        Assert.True(result.Outcome == RenewLoanOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The loan is renewed", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, RenewLoanOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, RenewLoanOutcome.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, RenewLoanOutcome.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, RenewLoanOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.OK, RenewLoanOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.NotFound, RenewLoanOutcome.InvalidResponse)]
    public async Task Rule_021_11_each_failed_answer_is_translated_as_in_brief_001_and_the_write_is_sent_once(HttpStatusCode status, RenewLoanOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await RenewAsync(host, 215);

        Assert.Equal(outcome, result.Outcome);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task Rule_021_11_a_401_to_the_write_is_an_authentication_failure_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.Unauthorized)));

        var result = await RenewAsync(host, 215);

        Assert.Equal(RenewLoanOutcome.AuthenticationFailed, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_021_11_a_connection_failure_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await RenewAsync(host, 215);

        Assert.Equal(RenewLoanOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_021_11_a_write_that_passes_the_deadline_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaRenewals.Renewed();
        });

        var pending = host.Resolve<IRenewLoanGateway>().RenewLoanAsync(KohaRenewals.Loan(215), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(RenewLoanOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaRenewals.Renewed();
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IRenewLoanGateway>().RenewLoanAsync(KohaRenewals.Loan(215), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Logs_no_part_of_kohas_answer()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Distinctive failure text","error_code":"internal_server_error"}""")));

        await RenewAsync(host, 215);

        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("Distinctive", logs, StringComparison.Ordinal);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<RenewLoanGatewayResult> RenewAsync(KohaTestHost host, int checkoutId) =>
        host.Resolve<IRenewLoanGateway>()
            .RenewLoanAsync(KohaRenewals.Loan(checkoutId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
