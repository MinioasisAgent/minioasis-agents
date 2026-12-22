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
            Account = new PatronAccount(7m, 0m, 7m, [new OwedCharge(153, 2m, "UNRETURNED", 5232), new OwedCharge(154, 5m, null, null)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{ "owed": 7, "payable": 5, "unappliedCredit": 0, "deferredOwed": 0 }"""), body),
            body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task List_patron_charges_passes_the_page_and_answers_with_the_contracts_shape()
    {
        var koha = new FakeFinesGateways
        {
            Charges = new ListedPage<AccountCharge>(31, [new AccountCharge(
                153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", 232, 233, "The Little Prince", "MO-0001", 1.5m, 1.5m, "UNRETURNED", 5232)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/charges?page=2&pageSize=10", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "total": 31, "charges": [{ "id": "153", "date": "2026-12-11T10:08:42+08:00", "kind": "overdue", "itemId": "232",
                  "titleId": "233", "title": "The Little Prince", "barcode": "MO-0001", "amount": 1.5, "owed": 1.5, "deferred": false,
                  "stillOnLoan": true }] }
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

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/charges/153/waiver", content: null, Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "fines.book_not_returned",
            "Book not checked in",
            "This fine is still growing, because the book has not been checked in. Waive it after it is checked in.");
    }

    [Fact]
    public async Task Waive_charge_of_a_charge_that_koha_does_not_find_for_the_patron_answers_404()
    {
        await using var factory = HostWith(new FakeFinesGateways());

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/charges/153/waiver", content: null, Token);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "fines.charge_not_found", "Charge not found", "This patron has no such charge.");
    }

    [Fact]
    public async Task Waive_charge_answers_204()
    {
        var koha = new FakeFinesGateways
        {
            Charge = new AccountCharge(
                153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", null, null, null, null, 1.5m, 1.5m, null, null),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/charges/153/waiver", content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Defer_charge_answers_204_and_stores_the_charge_number()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/charges/153/deferral", content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["defer 153"], koha.Marks);
    }

    [Fact]
    public async Task Defer_charge_of_a_deferred_charge_answers_409_already_deferred()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge(), Deferrals = [new PatronDeferral(7, 153)] };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/charges/153/deferral", content: null, Token);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "fines.already_deferred", "Already deferred", "This charge is already deferred.");
        Assert.Empty(koha.Marks);
    }

    [Fact]
    public async Task Undefer_charge_answers_204_and_deletes_the_attribute()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge(), Deferrals = [new PatronDeferral(7, 153)] };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/fines/charges/153/deferral", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["undefer 7"], koha.Marks);
    }

    [Fact]
    public async Task Undefer_charge_of_a_charge_that_is_not_deferred_answers_409_not_deferred()
    {
        var koha = new FakeFinesGateways { Charge = OwedCharge() };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().DeleteAsync("/api/v1/patrons/42/fines/charges/153/deferral", Token);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "fines.not_deferred", "Not deferred", "This charge is not deferred.");
    }

    [Fact]
    public async Task The_fines_and_the_charges_name_what_is_deferred()
    {
        var koha = new FakeFinesGateways
        {
            Account = new PatronAccount(6.5m, 0m, 6.5m, [new OwedCharge(153, 1.5m, null, null), new OwedCharge(154, 5m, null, null)]),
            Charges = new ListedPage<AccountCharge>(1, [OwedCharge()]),
            Deferrals = [new PatronDeferral(7, 153)],
        };
        await using var factory = HostWith(koha);

        using var fines = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines", Token);
        using var charges = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/charges?page=1&pageSize=10", Token);

        Assert.Equal(1.5m, JsonNode.Parse(await fines.Content.ReadAsStringAsync(Token))!["deferredOwed"]!.GetValue<decimal>());
        Assert.True(JsonNode.Parse(await charges.Content.ReadAsStringAsync(Token))!["charges"]![0]!["deferred"]!.GetValue<bool>());
    }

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

    private static Task<HttpResponseMessage> PayAsync(ApiTestHostFactory factory, string body, string contentType = "application/json")
    {
        var content = new StringContent(body, Encoding.UTF8, contentType);
        return factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/payment", content, Token);
    }
}
