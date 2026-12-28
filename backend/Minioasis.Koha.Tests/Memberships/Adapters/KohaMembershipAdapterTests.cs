using Microsoft.Extensions.Logging;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Memberships.Adapters;

/// <summary>The Koha adapter of brief 029: its requests and its translation of Koha's answers (ER-010).</summary>
public sealed class KohaMembershipAdapterTests
{
    private static readonly StoredMembership Stored = new("Tan", "BRANCH2", "GOLD", new DateOnly(2027, 6, 29), null);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reads_the_membership_and_the_booked_type_from_the_patron_with_its_attributes()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 7, ["type"] = "IDNUMBER", ["value"] = "900101011234" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 998, ["type"] = "NEXT_TYPE", ["value"] = "SILVER 2027-12-05" },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.Equal(
            new StoredMembership("Tan", KohaTestHost.LibraryId, "M3", new DateOnly(2027, 12, 4), new StoredBooking(998, "SILVER", new DateOnly(2027, 12, 5))),
            result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Get, new Uri("https://koha.test/api/v1/patrons/51")), (request.Method, request.Uri));
        Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task A_patron_without_next_type_has_no_booking()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.Null(result!.Booking);
    }

    [Fact]
    public async Task Brief_030_rule_9_reads_the_number_of_the_attribute_terminated_for_a_rejoin()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 990, ["type"] = "TERMINATED", ["value"] = "2027-02-01 rules" },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.Equal(990, result!.TerminationId);
        Assert.True(result.IsTerminated);
    }

    [Fact]
    public async Task A_patron_without_terminated_is_not_terminated()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.False(result!.IsTerminated);
    }

    public static TheoryData<string?, PaidFee?> StoredFees => new()
    {
        { "GOLD 100.00", new PaidFee("GOLD", 100m) },
        { "FREE 0.00", new PaidFee("FREE", 0m) },
        { null, null },
        { "", null },
        { "GOLD", null },
        { " 100.00", null },
        { "GOLD hundred", null },
        { "GOLD -100.00", null },
        { "GOLD 1,000.00", null },
    };

    /// <summary>A value that cannot be read keeps its number, so that the next save replaces it, and the read succeeds.</summary>
    [Theory]
    [MemberData(nameof(StoredFees))]
    public async Task Rule_11_reads_the_number_and_the_value_of_the_attribute_term_fee(string? value, PaidFee? expected)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 7, ["type"] = "IDNUMBER", ["value"] = "900101011234" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 501, ["type"] = "TERM_FEE", ["value"] = value },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.Equal(new StoredPaidFee(501, expected), result!.PaidFee);
    }

    [Fact]
    public async Task Rule_11_a_patron_without_term_fee_has_no_stored_fee()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        var result = await Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token);

        Assert.Null(result!.PaidFee);
    }

    public static TheoryData<string, string, object?> UnreadableMemberships => new()
    {
        { "expiry_date null", "expiry_date", null },
        { "expiry_date not a date", "expiry_date", "2027-02-30" },
        { "category_id empty", "category_id", "" },
        { "extended_attributes missing", "extended_attributes", Missing },
        { "NEXT_TYPE without a date", "extended_attributes", Attribute(998, "SILVER") },
        { "NEXT_TYPE with a bad date", "extended_attributes", Attribute(998, "SILVER 05/12/2027") },
        { "NEXT_TYPE without an id", "extended_attributes", Attribute(null, "SILVER 2027-12-05") },
        { "TERMINATED without an id", "extended_attributes", new object[] { new Dictionary<string, object?> { ["type"] = "TERMINATED", ["value"] = "2027-02-01 rules" } } },
    };

    /// <summary>A membership that cannot be read is an invalid response, so nothing is written.</summary>
    [Theory]
    [MemberData(nameof(UnreadableMemberships))]
    public async Task A_membership_that_cannot_be_read_is_an_invalid_response(string name, string field, object? value)
    {
        var patron = KohaPatrons.FullPatron(51);
        if (ReferenceEquals(value, Missing))
        {
            patron.Remove(field);
        }
        else
        {
            patron[field] = value;
        }

        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadMembershipAsync(KohaPatrons.Id(51), Token));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Reports_a_404_not_found_as_not_found_and_a_500_as_unavailable()
    {
        using var missing = new KohaTestHost(api: Answer(KohaPatrons.PatronNotFound));
        using var broken = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        var notFound = await Gateway(missing).ReadMembershipAsync(KohaPatrons.Id(51), Token);
        var unavailable = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(broken).ReadMembershipAsync(KohaPatrons.Id(51), Token));

        Assert.Null(notFound);
        Assert.Same(KohaErrorDefinitions.Unavailable, unavailable.Failure);
    }

    [Theory]
    [InlineData(MembershipCharge.Upgrade, "UPGRADE")]
    [InlineData(MembershipCharge.Renewal, "ACCOUNT_RENEW")]
    public async Task Rules_5_and_7_charge_with_the_debit_type_of_decision_4_and_return_the_new_charge(MembershipCharge kind, string debitType)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"account_line_id":458,"amount":27.4,"amount_outstanding":27.4,"type":"UPGRADE","patron_id":51}""")));

        var result = await Gateway(host).ChargeAsync(KohaPatrons.Id(51), kind, 27.40m, Token);

        Assert.Equal(458, result.Value);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/account/debits")), (request.Method, request.Uri));
        AssertBody($$"""{"amount":27.40,"type":"{{debitType}}","library_id":"MAIN"}""", request.Body);
    }

    [Fact]
    public async Task A_charge_whose_number_cannot_be_read_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, """{"amount":27.4}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).ChargeAsync(KohaPatrons.Id(51), MembershipCharge.Upgrade, 27.40m, Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task Rule_7_books_the_type_in_the_attribute_next_type()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"extended_attribute_id":998,"type":"NEXT_TYPE","value":"SILVER 2027-06-30"}""")));

        await Gateway(host).BookPatronTypeAsync(KohaPatrons.Id(51), "SILVER", new DateOnly(2027, 6, 30), Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes")), (request.Method, request.Uri));
        AssertBody("""{"type":"NEXT_TYPE","value":"SILVER 2027-06-30"}""", request.Body);
    }

    [Theory]
    [InlineData("GOLD", "100", "GOLD 100.00")]
    [InlineData("PLAT", "149.5", "PLAT 149.50")]
    [InlineData("FREE", "0", "FREE 0.00")]
    public async Task Rule_11_saves_the_fee_paid_in_the_attribute_term_fee_with_two_decimal_places(string type, string fee, string value)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"extended_attribute_id":501,"type":"TERM_FEE","value":"{{value}}"}""")));

        await Gateway(host).AddPaidFeeAsync(
            KohaPatrons.Id(51), new PaidFee(type, decimal.Parse(fee, System.Globalization.CultureInfo.InvariantCulture)), Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes")), (request.Method, request.Uri));
        AssertBody($$"""{"type":"TERM_FEE","value":"{{value}}"}""", request.Body);
    }

    /// <summary>Koha answers 400 when it lacks the attribute type. The use case catches the failure, so it must be logged here.</summary>
    [Fact]
    public async Task Rule_11_a_refused_save_of_the_fee_paid_is_a_logged_koha_failure()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"Tried to use an invalid attribute type. type=TERM_FEE","error_code":"invalid_attribute_type"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).AddPaidFeeAsync(KohaPatrons.Id(51), new PaidFee("GOLD", 100m), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>Koha answers 409 when the patron already has a booking, because NEXT_TYPE is not repeatable (test Koha, 26.11).</summary>
    [Fact]
    public async Task A_refused_booking_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Conflict,
            """{"error":"Tried to add more than one non-repeatable attributes. type=NEXT_TYPE value=FREE 2027-06-30"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).BookPatronTypeAsync(KohaPatrons.Id(51), "FREE", new DateOnly(2027, 6, 30), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task The_change_of_the_patron_sends_the_surname_library_and_category_and_only_the_dates_that_change()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        await Gateway(host).UpdateMembershipAsync(
            KohaPatrons.Id(51), Stored, new MembershipUpdate("GOLD", new DateOnly(2028, 6, 28), new DateOnly(2026, 12, 12)), Token);
        await Gateway(host).UpdateMembershipAsync(KohaPatrons.Id(51), Stored, new MembershipUpdate("SILVER", null, null), Token);

        Assert.All(host.Api.Requests, request =>
            Assert.Equal((HttpMethod.Put, new Uri("https://koha.test/api/v1/patrons/51")), (request.Method, request.Uri)));
        AssertBody(
            """{"surname":"Tan","library_id":"BRANCH2","category_id":"GOLD","expiry_date":"2028-06-28","date_renewed":"2026-12-12"}""",
            host.Api.Requests[0].Body);
        AssertBody("""{"surname":"Tan","library_id":"BRANCH2","category_id":"SILVER"}""", host.Api.Requests[1].Body);
    }

    [Fact]
    public async Task A_refused_change_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid category"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).UpdateMembershipAsync(KohaPatrons.Id(51), Stored, new MembershipUpdate("NOPE", null, null), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, "")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Attribute not found","error_code":"not_found"}""")]
    public async Task Rule_9_removes_the_booking_and_a_booking_that_is_already_gone_counts_as_removed(HttpStatusCode status, string body)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, body)));

        await Gateway(host).RemoveAttributeAsync(KohaPatrons.Id(51), 998, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Delete, new Uri("https://koha.test/api/v1/patrons/51/extended_attributes/998")), (request.Method, request.Uri));
    }

    /// <summary>The use case catches the failure of deleting the old fee paid, so it must be logged here.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    public async Task Rule_11_a_refused_delete_of_an_attribute_is_a_logged_koha_failure(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).RemoveAttributeAsync(KohaPatrons.Id(51), 501, Token));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Rules_5_and_7_pay_only_the_new_charge()
    {
        using var host = new KohaTestHost(api: Answer(KohaPatrons.PaymentRecorded));
        Assert.True(ChargeId.TryCreate("458", out var chargeId));

        await Gateway(host).RecordPaymentAsync(KohaPatrons.Id(51), chargeId, 27.40m, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, new Uri("https://koha.test/api/v1/patrons/51/account/credits")), (request.Method, request.Uri));
        AssertBody("""{"credit_type":"PAYMENT","amount":27.40,"account_lines_ids":[458],"library_id":"MAIN"}""", request.Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    public async Task Part_5_an_error_answer_to_the_payment_is_not_a_recorded_payment(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));
        Assert.True(ChargeId.TryCreate("458", out var chargeId));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).RecordPaymentAsync(KohaPatrons.Id(51), chargeId, 27.40m, Token));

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

        var pending = Gateway(host).ChargeAsync(KohaPatrons.Id(51), MembershipCharge.Upgrade, 27.40m, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Token));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task A_failure_is_logged_with_the_operation_and_the_patron_number_and_no_value_of_the_record()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Zqx18 Tan"}""")));
        var stored = Stored with
        {
            Surname = "Zqx18Surname"
        };

        var exception = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).UpdateMembershipAsync(KohaPatrons.Id(51), stored, new MembershipUpdate("GOLD", null, null), Token));

        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("updatePatron for patron 51", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Zqx18", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Message.Contains("Zqx18", StringComparison.Ordinal));
    }

    /// <summary>Marks a property that the answer leaves out.</summary>
    private static readonly object Missing = new();

    private static object[] Attribute(int? id, string value) =>
    [
        new Dictionary<string, object?> { ["extended_attribute_id"] = id, ["type"] = "NEXT_TYPE", ["value"] = value },
    ];

    private static IMembershipGateway Gateway(KohaTestHost host) => host.Resolve<IMembershipGateway>();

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
