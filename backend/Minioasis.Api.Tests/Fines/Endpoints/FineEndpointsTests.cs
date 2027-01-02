using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Fines.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Fines.Endpoints;

/// <summary>
/// The routes of brief 022 through the real endpoints, mappers, and use cases, with only the gateways replaced
/// (TS-005).
/// </summary>
public sealed class FineEndpointsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_patron_fines_answers_with_the_contracts_shape()
    {
        var koha = new FakeFinesGateways
        {
            Account = new PatronAccount(7m, 0m, 7m, [new OwedCharge(153, "OVERDUE", 2m, "UNRETURNED", 5232), new OwedCharge(154, "MANUAL", 5m, null, null)]),
            Deposit = 50,
            Held = 30.5m,
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{ "owed": 7, "payable": 5, "unappliedCredit": 0, "deposit": { "held": 30.5, "due": 50, "unpaid": 0, "unfinished": false } }"""), body),
            body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task List_patron_charges_passes_the_page_and_answers_with_the_contracts_shape()
    {
        var koha = new FakeFinesGateways
        {
            Charges = new ListedPage<AccountCharge>(31, [
                new AccountCharge(
                    153, At("2026-12-11T10:08:42+08:00"), "OVERDUE", 232, 233, "The Little Prince", "MO-0001", 1.5m, 1.5m, "UNRETURNED", 5232,
                    new ChargeLoan(At("2026-11-20T09:00:00+08:00"), At("2026-12-04T23:59:00+08:00"), null)),
                new AccountCharge(
                    154, At("2026-12-11T10:09:00+08:00"), "PROCESSING", 300, 301, "Le Petit Prince", "MO-0002", 2m, 0m, null, null,
                    new ChargeLoan(At("2026-11-01T09:00:00+08:00"), At("2026-11-15T23:59:00+08:00"), At("2026-11-14T16:00:00+08:00"))),
                new AccountCharge(155, At("2026-12-01T08:00:00+08:00"), "ACCOUNT", null, null, null, null, 10m, 0m, null, null),
                new AccountCharge(156, At("2026-12-01T08:00:00+08:00"), "DEPOSIT_KEPT", null, null, null, null, 50m, 0m, null, null, Note: "Damaged a book"),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/charges?page=2&pageSize=10", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "total": 31, "charges": [
                  { "id": "153", "date": "2026-12-11T10:08:42+08:00", "kind": "overdue", "itemId": "232",
                    "titleId": "233", "title": "The Little Prince", "barcode": "MO-0001", "amount": 1.5, "owed": 1.5,
                    "stillOnLoan": true,
                    "loan": { "checkoutDate": "2026-11-20T09:00:00+08:00", "dueDate": "2026-12-04T23:59:00+08:00", "checkinDate": null }, "note": null, "correctable": false },
                  { "id": "154", "date": "2026-12-11T10:09:00+08:00", "kind": "processing", "itemId": "300",
                    "titleId": "301", "title": "Le Petit Prince", "barcode": "MO-0002", "amount": 2, "owed": 0,
                    "stillOnLoan": false,
                    "loan": { "checkoutDate": "2026-11-01T09:00:00+08:00", "dueDate": "2026-11-15T23:59:00+08:00", "checkinDate": "2026-11-14T16:00:00+08:00" }, "note": null, "correctable": false },
                  { "id": "155", "date": "2026-12-01T08:00:00+08:00", "kind": "enrolment", "itemId": null,
                    "titleId": null, "title": null, "barcode": null, "amount": 10, "owed": 0,
                    "stillOnLoan": false, "loan": null, "note": null, "correctable": false },
                  { "id": "156", "date": "2026-12-01T08:00:00+08:00", "kind": "deposit_kept", "itemId": null,
                    "titleId": null, "title": null, "barcode": null, "amount": 50, "owed": 0,
                    "stillOnLoan": false, "loan": null, "note": "Damaged a book", "correctable": true }] }
                """),
            body), body?.ToJsonString());
        Assert.Equal((2, 10), (koha.LastPage!.Number, koha.LastPage.Size));
    }

    [Fact]
    public async Task Pay_fines_answers_204_and_the_amount_and_the_charges_reach_koha()
    {
        var koha = new FakeFinesGateways { OwedCharges = [FakeFinesGateways.ChargeOf(153, 5m), FakeFinesGateways.ChargeOf(154, 2m, checkoutId: 5232)] };
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":5.00}""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(5m, koha.PaidAmount);
        Assert.Equal([153], koha.PaidChargeIds);
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task Pay_fines_refuses_a_body_with_a_property_that_the_contract_does_not_name_without_calling_koha()
    {
        var koha = new FakeFinesGateways { OwedCharges = [FakeFinesGateways.ChargeOf(153, 5m)] };
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":5.00,"other":1}""");

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("""{}""", "application/json")]
    [InlineData("""{"amount":null}""", "application/json")]
    public async Task Pay_fines_refuses_a_body_without_an_amount_without_calling_koha(string body, string contentType)
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, body, contentType);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Pay_fines_with_a_changed_amount_answers_409_naming_the_amount_to_pay_now()
    {
        var koha = new FakeFinesGateways { OwedCharges = [FakeFinesGateways.ChargeOf(153, 6.5m)] };
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":5}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "fines.amount_changed", "Amount changed", "The amount to pay is now 6.50. Check the charges and pay again.");
        Assert.Null(koha.PaidAmount);
    }

    [Fact]
    public async Task Pay_fines_with_only_fines_of_books_still_on_loan_answers_409_nothing_owed()
    {
        var koha = new FakeFinesGateways { OwedCharges = [FakeFinesGateways.ChargeOf(153, 2m, checkoutId: 5232)] };
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":2}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "fines.nothing_owed",
            "Nothing owed",
            "This patron has nothing to pay now. Fines of books not yet checked in are paid after they are checked in.");
        Assert.Null(koha.PaidAmount);
    }

    [Fact]
    public async Task Waive_charge_of_the_fine_of_a_book_still_on_loan_answers_409_book_not_returned()
    {
        var koha = new FakeFinesGateways { Charge = FakeFinesGateways.ChargeOf(153, 2m, checkoutId: 5232) };
        await using var factory = HostWith(koha);

        using var response = await WaiveAsync(factory, """{"reason":"Checked in on time."}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "fines.book_not_returned",
            "Book not checked in",
            "This fine is still growing, because the book has not been checked in. Waive it after it is checked in.");
    }

    [Fact]
    public async Task Waive_charge_of_a_deposit_entry_answers_409_not_waivable()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() with { DebitType = "DEPOSIT" } };
        await using var factory = HostWith(koha);

        using var response = await WaiveAsync(factory, """{"reason":"Checked in on time."}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "fines.not_waivable", "Cannot be waived", "A deposit entry cannot be waived.");
        Assert.Null(koha.WaiverReason);
    }

    [Fact]
    public async Task Waive_charge_of_a_charge_that_koha_does_not_find_for_the_patron_answers_404()
    {
        await using var factory = HostWith(new FakeFinesGateways());

        using var response = await WaiveAsync(factory, """{"reason":"Checked in on time."}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "fines.charge_not_found", "Charge not found", "This patron has no such charge.");
    }

    [Fact]
    public async Task Waive_charge_answers_204_and_the_reason_reaches_koha()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() };
        await using var factory = HostWith(koha);

        using var response = await WaiveAsync(factory, """{"reason":"Checked in on time."}""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Checked in on time.", koha.WaiverReason);
    }

    [Theory]
    [InlineData("""{}""", "application/json")]
    [InlineData("""{"reason":null}""", "application/json")]
    [InlineData("""{"reason":"  "}""", "application/json")]
    [InlineData("""{"reason":"Checked in on time."}""", "text/plain")]
    public async Task Waive_charge_refuses_a_body_without_a_reason_or_with_another_content_type_without_calling_koha(
        string body,
        string contentType)
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() };
        await using var factory = HostWith(koha);

        using var response = await WaiveAsync(factory, body, contentType);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task List_patron_credits_answers_with_the_contracts_shape()
    {
        var koha = new FakeFinesGateways
        {
            Credits = new ListedPage<AccountCredit>(2, [
                new AccountCredit(171, At("2026-12-29T10:09:30+08:00"), "WRITEOFF", 1.25m, "Checked in on time."),
                new AccountCredit(170, At("2026-12-11T10:09:30+08:00"), "PAYMENT", 5m, string.Empty),
            ]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/credits?page=1&pageSize=20", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "total": 2, "credits": [
                  { "id": "171", "date": "2026-12-29T10:09:30+08:00", "kind": "waiver", "amount": 1.25, "reason": "Checked in on time.", "correctable": 1.25 },
                  { "id": "170", "date": "2026-12-11T10:09:30+08:00", "kind": "payment", "amount": 5, "reason": null, "correctable": 5 }] }
                """),
            body), body?.ToJsonString());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Brief_030_decision_5_the_deferral_route_no_longer_exists_and_writes_nothing(string method)
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() };
        await using var factory = HostWith(koha);

        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/patrons/42/fines/charges/153/deferral");
        using var response = await factory.CreateStaffClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(koha.Marks);
    }

    private static DateTimeOffset At(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);

    private static AccountCharge OwedCharge() =>
        new(153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", null, null, null, null, 1.5m, 1.5m, null, null);

    private static ApiTestHostFactory HostWith(FakeFinesGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IPatronAccountGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IPatronAccountGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.RemoveAll<IPatronMarkGateway>();
            services.AddSingleton<IPatronMarkGateway>(koha);
        });

    private static Task<HttpResponseMessage> PayAsync(ApiTestHostFactory factory, string body, string contentType = "application/json") =>
        PostAsync(factory, "/api/v1/patrons/42/fines/payment", body, contentType);

    private static Task<HttpResponseMessage> WaiveAsync(ApiTestHostFactory factory, string body, string contentType = "application/json") =>
        PostAsync(factory, "/api/v1/patrons/42/fines/charges/153/waiver", body, contentType);

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string path, string body, string contentType)
    {
        var content = new StringContent(body, Encoding.UTF8, contentType);
        return factory.CreateStaffClient().PostAsync(path, content, Token);
    }
}
