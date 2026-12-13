using Microsoft.Extensions.Logging;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

/// <summary>The attributes <c>DEFERRED</c> and <c>TERMINATED</c> of brief 030 (rules 5 and 6, and part 5).</summary>
public sealed class KohaPatronMarkAdapterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_5_a_deferral_stores_the_attribute_deferred_with_the_charge_number()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"extended_attribute_id":991,"type":"DEFERRED","value":"153"}""")));
        Assert.True(ChargeId.TryCreate("153", out var chargeId));

        var outcome = await Gateway(host).AddDeferralAsync(KohaPatrons.Id(51), chargeId, Token);

        Assert.Equal(PatronMarkOutcome.Done, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes")), (request.Method, request.Uri));
        AssertBody("""{"type":"DEFERRED","value":"153"}""", request.Body);
    }

    [Theory]
    [InlineData(TerminationReason.DepositWithdrawn, "2027-02-01 withdrawn")]
    [InlineData(TerminationReason.RulesBroken, "2027-02-01 rules")]
    public async Task Rule_6_a_termination_stores_the_attribute_terminated_with_the_date_and_the_reason(TerminationReason reason, string value)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        var outcome = await Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), reason, Token);

        Assert.Equal(PatronMarkOutcome.Done, outcome);
        AssertBody($$"""{"type":"TERMINATED","value":"{{value}}"}""", Assert.Single(host.Api.Requests).Body);
    }

    /// <summary>Koha answers 409 to a second <c>TERMINATED</c>, because the type is not repeatable (test Koha, 26.11).</summary>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, PatronMarkOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.BadRequest, PatronMarkOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.InternalServerError, PatronMarkOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, PatronMarkOutcome.AuthenticationFailed)]
    public async Task Part_5_an_error_answer_to_a_store_is_its_outcome_and_is_not_sent_again(HttpStatusCode status, PatronMarkOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        var outcome = await Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, Token);

        Assert.Equal(expected, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, "", PatronMarkOutcome.Done)]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Attribute not found","error_code":"not_found"}""", PatronMarkOutcome.Done)]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Patron not found"}""", PatronMarkOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"x"}""", PatronMarkOutcome.Unavailable)]
    public async Task Rule_5_undo_deletes_the_attribute_and_one_that_is_already_gone_counts_as_deleted(
        HttpStatusCode status,
        string body,
        PatronMarkOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, body)));

        var outcome = await Gateway(host).RemoveDeferralAsync(KohaPatrons.Id(51), new PatronDeferral(991, 153), Token);

        Assert.Equal(expected, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Delete, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes/991")), (request.Method, request.Uri));
    }

    [Fact]
    public async Task Part_5_a_write_is_sent_one_time_and_the_deadline_makes_it_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.Created);
        });

        var pending = Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(PatronMarkOutcome.Unavailable, await pending.WaitAsync(Wait.Limit, Token));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task A_lost_connection_is_unavailable_and_a_failure_to_get_a_token_is_an_authentication_failure()
    {
        using var lost = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());
        using var refused = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var unavailable = await Gateway(lost).RemoveDeferralAsync(KohaPatrons.Id(51), new PatronDeferral(991, 153), Token);
        var unauthenticated = await Gateway(refused).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, Token);

        Assert.Equal(PatronMarkOutcome.Unavailable, unavailable);
        Assert.Equal(PatronMarkOutcome.AuthenticationFailed, unauthenticated);
        Assert.Empty(refused.Api.Requests);
    }

    [Fact]
    public async Task A_failure_is_logged_with_the_operation_and_the_patron_number_and_without_the_value()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Zqx30 value"}""")));

        await Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, Token);

        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal(("addPatronAttribute", 51), (failure.Values["KohaOperation"], failure.Values["PatronId"]));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("Zqx30", StringComparison.Ordinal));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("2027-02-01 rules", StringComparison.Ordinal));
    }

    private static IPatronMarkGateway Gateway(KohaTestHost host) => host.Resolve<IPatronMarkGateway>();

    private static void AssertBody(string expected, string? actual)
    {
        var body = Assert.IsType<JsonObject>(JsonNode.Parse(actual!));
        var wanted = JsonNode.Parse(expected)!.AsObject();
        Assert.Equal(wanted.Select(pair => pair.Key), body.Select(pair => pair.Key));
        Assert.True(JsonNode.DeepEquals(wanted, body), $"The body differs: {actual}");
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());
}
