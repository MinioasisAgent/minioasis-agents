using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Returns.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Returns.Endpoints;

/// <summary>
/// <c>returnBook</c> and <c>listRecentReturns</c> through the real endpoints, mapper, and use cases, with only the
/// gateways replaced (TS-005).
/// </summary>
public sealed class ReturnEndpointsTests
{
    [Fact]
    public async Task Returns_the_book_and_answers_200_and_the_trimmed_barcode_reaches_koha()
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"  mo-30001 "}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "bibliographicRecordId": "12", "barcode": "30001", "title": "The Little Prince",
                  "returnedAt": "2026-12-08T10:15:00+08:00", "dueDate": "2026-12-20T23:59:00+08:00",
                  "daysLate": 0, "damaged": false,
                  "patron": { "id": "42", "cardNumber": "1043", "name": "Mei Ling Tan" },
                  "reservation": null }
                """),
            body), body?.ToJsonString());
        Assert.Equal("mo-30001", koha.LastBarcode!.Value);
        Assert.Equal(["return"], koha.Log);
    }

    [Fact]
    public async Task Rules_044_1_to_3_with_damaged_true_the_copy_is_marked_then_returned_and_the_answer_is_late_and_damaged()
    {
        var koha = new FakeReturnGateways
        {
            // Due on 20 December at 23:59 in Kuala Lumpur, the library's time zone of the test host; returned on the 23rd.
            Return = ReturnBookGatewayResult.Returned(FakeReturnGateways.Book(null, returnedAt: "2026-12-23T09:00:00+08:00", damaged: true)),
        };
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"30001","damaged":true}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.Equal((3, true), (body["daysLate"]!.GetValue<int>(), body["damaged"]!.GetValue<bool>()));
        Assert.Equal(["find", "mark 12 17", "return"], koha.Log);
    }

    [Theory]
    [InlineData("""{"barcode":"30001","damaged":false}""")]
    [InlineData("""{"barcode":"30001"}""")]
    public async Task Rule_044_7_with_damaged_false_or_missing_only_the_return_is_sent(string body)
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["return"], koha.Log);
    }

    [Fact]
    public async Task Rule_044_4_with_damaged_true_a_copy_not_on_loan_answers_409_not_on_loan_and_nothing_is_written()
    {
        var koha = new FakeReturnGateways();
        koha.Copy = koha.Copy! with
        {
            OnLoan = false
        };
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"30001","damaged":true}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "returns.not_on_loan", "Not on loan", "The book with barcode 30001 is not on loan.");
        Assert.Equal(["find"], koha.Log);
    }

    [Fact]
    public async Task Rule_044_4_with_damaged_true_an_unknown_barcode_answers_404_book_not_found_and_nothing_is_written()
    {
        var koha = new FakeReturnGateways { Copy = null };
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"30001","damaged":true}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "returns.book_not_found", "Book not found", "No book has the barcode 30001.");
        Assert.Equal(["find"], koha.Log);
    }

    [Fact]
    public async Task Rule_044_1_each_recent_return_has_its_days_late()
    {
        var koha = new FakeReturnGateways
        {
            Recent = new ListedPage<ReturnedLoan>(
            2,
            [
                new(12, "30001", "T", FakeReturnGateways.At("2026-12-21T00:30:00+08:00"), FakeReturnGateways.At("2026-12-20T23:59:00+08:00"), null),
                new(12, "30002", "T", FakeReturnGateways.At("2026-12-20T23:59:00+08:00"), FakeReturnGateways.At("2026-12-20T23:59:00+08:00"), null),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/returns?page=1&pageSize=20", TestContext.Current.CancellationToken);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.Equal([1, 0], body["returns"]!.AsArray().Select(entry => entry!["daysLate"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_set_aside_names_the_reader_without_an_error()
    {
        var koha = new FakeReturnGateways
        {
            Return = ReturnBookGatewayResult.Returned(FakeReturnGateways.Book(
                FoundReservation.SetAsideFor(FakeReturnGateways.Patron(57, "219", "Zhi Hao", "Wang")))),
        };
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"30001"}""");

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "setAside": true, "errorCode": null, "traceId": null,
                  "reader": { "id": "57", "cardNumber": "219", "name": "Zhi Hao Wang" } }
                """),
            body["reservation"]), body.ToJsonString());
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_not_set_aside_carries_the_code_and_the_trace_id_under_which_kohas_cause_is_logged()
    {
        var koha = new FakeReturnGateways
        {
            Return = ReturnBookGatewayResult.Returned(FakeReturnGateways.Book(
                FoundReservation.NotSetAside("hold_auto_fill_failed error_code hold_not_found"))),
        };
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, """{"barcode":"30001"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        var reservation = body["reservation"]!.AsObject();
        Assert.Equal(["setAside", "errorCode", "traceId", "reader"], reservation.Select(property => property.Key));
        Assert.False(reservation["setAside"]!.GetValue<bool>());
        Assert.Equal("returns.reservation_not_set_aside", reservation["errorCode"]!.GetValue<string>());
        Assert.Null(reservation["reader"]);
        var traceId = reservation["traceId"]!.GetValue<string>();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        Assert.Equal("Mei Ling Tan", body["patron"]!["name"]!.GetValue<string>());

        var logged = Assert.Single(factory.Logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal(traceId, logged.Values["TraceId"]);
        Assert.Equal("returns.reservation_not_set_aside", logged.Values["ErrorCode"]);
        Assert.Equal("hold_auto_fill_failed error_code hold_not_found", logged.Values["KohaCause"]);
        // The random trace id is taken out, because its hexadecimal digits can contain the card number 1043 by chance.
        var logText = string.Join('\n', [logged.Message, .. logged.Values.Select(pair => $"{pair.Key}={pair.Value}")])
            .Replace(traceId, string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Mei Ling", logText, StringComparison.Ordinal);
        Assert.DoesNotContain("1043", logText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_016_6_lists_one_page_of_the_recent_returns_with_kohas_total_and_null_for_what_koha_no_longer_holds()
    {
        var koha = new FakeReturnGateways
        {
            Recent = new ListedPage<ReturnedLoan>(
            47,
            [
                new(12, "30001", "The Little Prince", FakeReturnGateways.At("2026-12-08T10:15:00+08:00"), FakeReturnGateways.At("2026-12-20T23:59:00+08:00"), FakeReturnGateways.Patron(42, null, null, "Tan")),
                new(null, null, null, FakeReturnGateways.At("2026-12-07T09:00:00+00:00"), FakeReturnGateways.At("2026-12-19T23:59:00+00:00"), null),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/returns?page=2&pageSize=30", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((2, 30), (koha.LastPage!.Number, koha.LastPage.Size));
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "total": 47, "returns": [
                  { "bibliographicRecordId": "12", "barcode": "30001", "title": "The Little Prince",
                    "returnedAt": "2026-12-08T10:15:00+08:00", "dueDate": "2026-12-20T23:59:00+08:00",
                    "daysLate": 0, "patron": { "id": "42", "cardNumber": null, "name": "Tan" } },
                  { "bibliographicRecordId": null, "barcode": null, "title": null,
                    "returnedAt": "2026-12-07T09:00:00+00:00", "dueDate": "2026-12-19T23:59:00+00:00",
                    "daysLate": 0, "patron": null }
                ] }
                """),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task Lists_no_returns_as_an_empty_array_with_a_total_of_0()
    {
        await using var factory = HostWith(new FakeReturnGateways());

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/returns?page=1&pageSize=20", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"total":0,"returns":[]}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?pageSize=20")]
    [InlineData("?page=1")]
    [InlineData("?page=0&pageSize=20")]
    [InlineData("?page=1&pageSize=0")]
    [InlineData("?page=1&pageSize=101")]
    [InlineData("?page=one&pageSize=20")]
    [InlineData("?page=1.5&pageSize=20")]
    [InlineData("?page=1&page=2&pageSize=20")]
    public async Task Rule_016_6_returns_400_invalid_page_without_calling_koha(string query)
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync($"/api/v1/returns{query}", TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "returns.invalid_page",
            "Invalid page",
            "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Equal(0, koha.Calls);
    }

    public static TheoryData<string, string?, string?> RefusedBodies => new()
    {
        { "barcode missing", """{"code":"30001"}""", "application/json" },
        { "barcode null", """{"barcode":null}""", "application/json" },
        { "damaged text", """{"barcode":"30001","damaged":"true"}""", "application/json" },
        { "damaged number", """{"barcode":"30001","damaged":1}""", "application/json" },
        { "damaged null", """{"barcode":"30001","damaged":null}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(RefusedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/returns") { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls == 0, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \\t\\u3000 ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_008_1_returns_400_invalid_barcode_without_calling_koha(string barcode)
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);

        using var response = await ReturnAsync(factory, $$"""{"barcode":"{{barcode}}"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "returns.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters.");
        Assert.Equal(0, koha.Calls);
    }

    public static TheoryData<ReturnBookOutcome, HttpStatusCode, string, string, string> Refusals => new()
    {
        { ReturnBookOutcome.BookNotFound, HttpStatusCode.NotFound, "returns.book_not_found", "Book not found", "No book has the barcode 30001." },
        { ReturnBookOutcome.NotOnLoan, HttpStatusCode.Conflict, "returns.not_on_loan", "Not on loan", "The book with barcode 30001 is not on loan." },
        { ReturnBookOutcome.Refused, HttpStatusCode.Conflict, "returns.refused", "Check-in refused", "The book with barcode 30001 was not checked in. Tell the maintainer." },
        { ReturnBookOutcome.Withdrawn, HttpStatusCode.Conflict, "returns.withdrawn", "Copy withdrawn", "The copy with barcode 30001 is withdrawn. On the title's page, choose Put back under Action first, then check it in if it is on loan." },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Rules_008_3_and_055_5_answers_each_outcome_staff_can_act_on_with_its_status_and_text(
        ReturnBookOutcome outcome,
        HttpStatusCode status,
        string code,
        string title,
        string detail)
    {
        await using var factory = HostWith(new FakeReturnGateways { Return = ReturnBookGatewayResult.Failed(outcome) });

        using var response = await ReturnAsync(factory, """{"barcode":" 30001 "}""");

        await ProblemAssert.HasShapeAsync(response, status, code, title, detail);
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeReturnGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"barcode":"30001"}""", Encoding.UTF8, "application/json");

        using var returned = await factory.CreateClient().PostAsync("/api/v1/returns", content, TestContext.Current.CancellationToken);
        using var listed = await factory.CreateClient().GetAsync("/api/v1/returns?page=1&pageSize=20", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, returned.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listed.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeReturnGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IReturnBookGateway>();
            services.RemoveAll<IListRecentReturnsGateway>();
            services.AddSingleton<IReturnBookGateway>(koha);
            services.AddSingleton<IListRecentReturnsGateway>(koha);
        });

    private static Task<HttpResponseMessage> ReturnAsync(ApiTestHostFactory factory, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync("/api/v1/returns", content, TestContext.Current.CancellationToken);
    }
}
