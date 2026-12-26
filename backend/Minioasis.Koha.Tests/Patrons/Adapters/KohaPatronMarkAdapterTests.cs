using Microsoft.Extensions.Logging;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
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

        await Gateway(host).AddDeferralAsync(KohaPatrons.Id(51), chargeId, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes")), (request.Method, request.Uri));
        AssertBody("""{"type":"DEFERRED","value":"153"}""", request.Body);
    }

    [Theory]
    [InlineData(TerminationReason.DepositWithdrawn, null, null, "2027-02-01 withdrawn")]
    [InlineData(TerminationReason.DepositDonated, 37.5, null, "2027-02-01 donated 37.50")]
    [InlineData(TerminationReason.DepositDonated, 0.01, null, "2027-02-01 donated 0.01")]
    [InlineData(TerminationReason.RulesBroken, null, "Damaged a book", "2027-02-01 rules Damaged a book")]
    [InlineData(TerminationReason.RulesBroken, null, "弄坏了书 très abîmé", "2027-02-01 rules 弄坏了书 très abîmé")]
    public async Task Rule_6_a_termination_stores_the_attribute_terminated_with_the_date_the_reason_and_its_detail(
        TerminationReason reason,
        double? donated,
        string? explanation,
        string value)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), reason, (decimal?)donated, explanation, Token);

        AssertBody($$"""{"type":"TERMINATED","value":"{{value}}"}""", Assert.Single(host.Api.Requests).Body);
    }

    /// <summary>Koha answers 409 to a second <c>TERMINATED</c>, because the type is not repeatable (test Koha, 26.11).</summary>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "koha.invalid_response")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    public async Task Part_5_an_error_answer_to_a_store_is_its_failure_and_is_not_sent_again(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, null, "Zqx31 broke", Token));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, "")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Attribute not found","error_code":"not_found"}""")]
    public async Task Rule_5_undo_deletes_the_attribute_and_one_that_is_already_gone_counts_as_deleted(HttpStatusCode status, string body)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, body)));

        await Gateway(host).RemoveDeferralAsync(KohaPatrons.Id(51), new PatronDeferral(991, 153), Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Delete, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes/991")), (request.Method, request.Uri));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Patron not found"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"x"}""", "koha.unavailable")]
    public async Task Rule_5_undo_translates_each_other_answer_into_its_failure(HttpStatusCode status, string body, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, body)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).RemoveDeferralAsync(KohaPatrons.Id(51), new PatronDeferral(991, 153), Token));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_5_a_write_is_sent_one_time_and_the_deadline_makes_it_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.Created);
        });

        var pending = Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, null, "Damaged a book", CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Token));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task A_failure_is_logged_with_the_operation_and_the_patron_number_and_without_the_value()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Zqx30 value"}""")));

        await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).AddTerminationAsync(KohaPatrons.Id(51), new DateOnly(2027, 2, 1), TerminationReason.RulesBroken, null, "Zqx31 broke", Token));

        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("addPatronAttribute for a mark of patron 51", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("Zqx30", StringComparison.Ordinal));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("2027-02-01 rules", StringComparison.Ordinal));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("Zqx31", StringComparison.Ordinal));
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
