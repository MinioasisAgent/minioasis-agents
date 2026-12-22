using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Loans.Adapters;

/// <summary>
/// <see cref="ICheckOutAnywayGateway"/> of <c>KohaCheckOutBookAdapter</c>: the Koha requests of "check out anyway"
/// (brief 045, part 3).
/// </summary>
public sealed class KohaCheckOutAnywayAdapterTests
{
    private static readonly LoanCopy Copy = new(Item(232), 233, "MO-0001", "The Little Prince", 45.9m);

    [Fact]
    public async Task Finds_the_copy_by_its_exact_barcode_with_the_fields_of_its_loan()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        var copy = await Gateway(host).FindCopyAsync(KohaLoans.Barcode("MO-0001"), Cancellation);

        Assert.Equal(new LoanCopy(Item(232), 233, "MO-0001", "The Little Prince", null), copy);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("?external_id=MO-0001&_match=exact", request.Uri.Query);
        Assert.Equal(["biblio"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task A_barcode_that_no_item_has_is_no_copy()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(items: () => KohaLoans.Items()));

        Assert.Null(await Gateway(host).FindCopyAsync(KohaLoans.Barcode("MO-9999"), Cancellation));
    }

    [Fact]
    public async Task Rule_2_an_answer_without_codes_is_available_and_asks_for_this_patron_and_item()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            warnings: new JsonObject { ["PREVISSUE"] = 1 })));

        var availability = await AvailabilityAsync(host);

        Assert.Equal(CheckOutAvailabilityOutcome.Available, availability.Outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/checkouts/availability", request.Uri.AbsolutePath);
        Assert.Equal("?patron_id=42&item_id=232", request.Uri.Query);
    }

    [Fact]
    public async Task Rule_4_only_reserved_is_a_reservation_in_the_queue_with_the_answers_confirmation_token()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.ReservedAvailability("RESERVED")));

        var availability = await AvailabilityAsync(host);

        Assert.True(availability.IsReservedForAnother);
        Assert.Equal(KohaLoans.ReservationToken, availability.ConfirmationToken);
    }

    [Fact]
    public async Task Rule_3_only_reserve_waiting_is_a_copy_set_aside_with_the_reserve_id_of_the_confirmations()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () =>
            KohaLoans.ReservedAvailability("RESERVE_WAITING", reserveId: JsonValue.Create(158))));

        var availability = await AvailabilityAsync(host);

        Assert.True(availability.IsSetAsideForAnother);
        Assert.Equal(158, availability.ReservationId.Value);
    }

    // Brief 007, rule 4, answers RESERVED or RESERVE_WAITING with NOT_FOR_LOAN as reserved; here the other code decides.
    [Theory]
    [InlineData("RESERVED", "EXPIRED", CheckOutBookOutcome.PatronExpired)]
    [InlineData("RESERVE_WAITING", "ISSUED_TO_ANOTHER", CheckOutBookOutcome.OnLoanToAnother)]
    [InlineData("RESERVE_WAITING", "NOT_FOR_LOAN", CheckOutBookOutcome.NotForLoan)]
    [InlineData("RESERVED", "TRANSFERRED", CheckOutBookOutcome.Reserved)]
    [InlineData("RESERVED", "TOO_MANY", CheckOutBookOutcome.TooMany)]
    public async Task Rule_2_any_other_code_refuses_with_its_row_of_brief_007(string reservation, string other, CheckOutBookOutcome outcome)
    {
        using var inConfirms = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            confirms: new JsonObject { [reservation] = 1, [other] = 1, ["reserve_id"] = 7 })));
        using var inBlockers = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () =>
            KohaLoans.ReservedAvailability(reservation, blockers: new JsonObject { [other] = 1 })));

        foreach (var host in new[] { inConfirms, inBlockers })
        {
            var availability = await AvailabilityAsync(host);

            Assert.True(availability.IsBlocked);
            Assert.Equal(outcome, availability.Refusal.Outcome);
        }
    }

    [Fact]
    public async Task Rule_2_codes_of_no_row_refuse_with_only_those_codes()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () =>
            KohaLoans.ReservedAvailability("RESERVE_WAITING", blockers: new JsonObject { ["AGE_RESTRICTION"] = "12" })));

        var availability = await AvailabilityAsync(host);

        Assert.True(availability.IsBlocked);
        Assert.Equal(CheckOutBookOutcome.Refused, availability.Refusal.Outcome);
        Assert.Equal(["AGE_RESTRICTION"], availability.Refusal.Reasons);
    }

    public static TheoryData<string, string> UnusableReservations => new()
    {
        { "RESERVE_WAITING without reserve_id", """{"blockers":{},"confirms":{"RESERVE_WAITING":1},"confirmation_token":"t"}""" },
        { "RESERVE_WAITING with a reserve_id that is text", """{"blockers":{},"confirms":{"RESERVE_WAITING":1,"reserve_id":"7"},"confirmation_token":"t"}""" },
        { "RESERVE_WAITING with reserve_id 0", """{"blockers":{},"confirms":{"RESERVE_WAITING":1,"reserve_id":0},"confirmation_token":"t"}""" },
        { "RESERVED without a token", """{"blockers":{},"confirms":{"RESERVED":1,"reserve_id":7}}""" },
        { "RESERVED with a null token", """{"blockers":{},"confirms":{"RESERVED":1,"reserve_id":7},"confirmation_token":null}""" },
        { "RESERVED with an empty token", """{"blockers":{},"confirms":{"RESERVED":1,"reserve_id":7},"confirmation_token":""}""" },
        { "no confirms", """{"blockers":{},"confirmation_token":"t"}""" },
    };

    [Theory]
    [MemberData(nameof(UnusableReservations))]
    public async Task An_answer_that_lacks_what_the_reservation_needs_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AvailabilityAsync(host));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "koha.unavailable")]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.NotFound, "koha.invalid_response")]
    public async Task A_failed_availability_answer_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaResponses.Status(status)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AvailabilityAsync(host));

        Assert.Equal(code, failure.Failure.Code);
    }

    [Fact]
    public async Task Part_3_the_other_patrons_data_and_the_token_are_never_logged()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(
            availability: () => KohaLoans.ReservedAvailability("RESERVE_WAITING"),
            editHold: () => KohaResponses.Json(HttpStatusCode.OK, """{"hold_id":7}"""),
            checkout: () => KohaResponses.Status(HttpStatusCode.InternalServerError)));
        var gateway = Gateway(host);

        await gateway.CheckAvailabilityAsync(KohaLoans.Patron(42), Copy, Cancellation);
        await gateway.PutReservationFirstInQueueAsync(Reservation(7), Cancellation);
        await Assert.ThrowsAsync<KohaFailedException>(() => gateway.CheckOutAsync(KohaLoans.Patron(42), Copy, KohaLoans.ReservationToken, Cancellation));

        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain(KohaLoans.OtherBorrowerName, logs, StringComparison.Ordinal);
        Assert.DoesNotContain("556677", logs, StringComparison.Ordinal);
        Assert.DoesNotContain("3001", logs, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJ", logs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_3_puts_the_reservation_back_with_exactly_priority_1_no_last_day_and_no_item()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        var found = await Gateway(host).PutReservationFirstInQueueAsync(Reservation(158), Cancellation);

        Assert.True(found);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/api/v1/holds/158", request.Uri.AbsolutePath);
        Assert.Equal("", request.Uri.Query);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"priority":1,"expiration_date":null,"item_id":null}"""), JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Rule_5_a_404_not_found_means_that_the_reservation_no_longer_exists()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(editHold: () =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Hold not found","error_code":"not_found"}""")));

        Assert.False(await Gateway(host).PutReservationFirstInQueueAsync(Reservation(7), Cancellation));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """<html>Not Found</html>""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Bad request"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Authorization failure. Missing required permission(s)."}""", "koha.authentication_failed")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}""", "koha.unavailable")]
    public async Task Rule_5_any_other_answer_to_the_put_back_is_translated_as_in_brief_001_and_not_sent_again(HttpStatusCode status, string json, string code)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(editHold: () => KohaResponses.Json(status, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).PutReservationFirstInQueueAsync(Reservation(7), Cancellation));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("editHold", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_5_a_put_back_that_passes_the_deadline_is_unavailable_and_is_not_sent_again()
    {
        var checkingOut = KohaLoans.CheckingOut();
        using var host = new KohaTestHost(api: async (request, token) =>
        {
            if (request.Method == HttpMethod.Patch)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return await checkingOut(request, token);
        });

        var pending = Gateway(host).PutReservationFirstInQueueAsync(Reservation(7), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Cancellation));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_5_a_401_to_the_put_back_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(editHold: () => KohaResponses.Status(HttpStatusCode.Unauthorized)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).PutReservationFirstInQueueAsync(Reservation(7), Cancellation));

        Assert.Same(KohaErrorDefinitions.AuthenticationFailed, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_4_checks_out_with_the_confirmation_token_in_the_query_and_returns_the_loan_of_the_copy()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        var result = await Gateway(host).CheckOutAsync(KohaLoans.Patron(42), Copy, KohaLoans.ReservationToken, Cancellation);

        Assert.True(result.IsCheckedOut);
        Assert.Equal(232, result.Loan.ItemId.Value);
        Assert.Equal(233, result.Loan.BibliographicRecordId);
        Assert.Equal("MO-0001", result.Loan.Barcode);
        Assert.Equal("The Little Prince", result.Loan.Title);
        Assert.Equal(45.9m, result.Loan.Price);
        Assert.Equal(77, result.Loan.LoanId.Value);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/api/v1/checkouts", request.Uri.AbsolutePath);
        Assert.Equal("?confirmation=" + Uri.EscapeDataString(KohaLoans.ReservationToken), request.Uri.Query);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"item_id":232,"patron_id":42}"""), JsonNode.Parse(request.Body!)), request.Body);
    }

    [Fact]
    public async Task Rule_2_checks_out_without_a_token_as_brief_007_does()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        var result = await Gateway(host).CheckOutAsync(KohaLoans.Patron(42), Copy, confirmationToken: null, Cancellation);

        Assert.True(result.IsCheckedOut);
        Assert.Equal("", Assert.Single(host.Api.Requests).Uri.Query);
    }

    [Theory]
    [InlineData(HttpStatusCode.PreconditionFailed, """{"error":"Confirmation error"}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Checkout not authorized ()"}""")]
    public async Task Rule_5_a_refusal_of_the_check_out_is_a_refusal_as_brief_007_rule_6_says(HttpStatusCode status, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () => KohaResponses.Json(status, json)));

        var result = await Gateway(host).CheckOutAsync(KohaLoans.Patron(42), Copy, KohaLoans.ReservationToken, Cancellation);

        Assert.Equal(CheckOutBookOutcome.Refused, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_5_a_check_out_that_passes_the_deadline_is_unavailable_and_is_not_sent_again()
    {
        var checkingOut = KohaLoans.CheckingOut();
        using var host = new KohaTestHost(api: async (request, token) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return await checkingOut(request, token);
        });

        var pending = Gateway(host).CheckOutAsync(KohaLoans.Patron(42), Copy, KohaLoans.ReservationToken, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Cancellation));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ICheckOutAnywayGateway Gateway(KohaTestHost host) => host.Resolve<ICheckOutAnywayGateway>();

    private static Task<CheckOutAvailabilityGatewayResult> AvailabilityAsync(KohaTestHost host) =>
        Gateway(host).CheckAvailabilityAsync(KohaLoans.Patron(42), Copy, Cancellation).WaitAsync(Wait.Limit, Cancellation);

    private static Application.Items.Models.ItemId Item(int value) =>
        Application.Items.Models.ItemId.TryCreate(value, out var itemId) ? itemId : throw new ArgumentOutOfRangeException(nameof(value));

    private static ReservationId Reservation(int value) =>
        ReservationId.TryCreate(value, out var reservationId) ? reservationId : throw new ArgumentOutOfRangeException(nameof(value));
}
