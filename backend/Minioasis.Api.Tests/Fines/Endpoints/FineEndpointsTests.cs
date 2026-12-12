using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Fines.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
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
        var koha = new FakeFinesGateways { Loans = [FakeFinesGateways.Loan(232, "2020-01-01T23:59:00+08:00")] };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(5m, body["owed"]!.GetValue<decimal>());
        Assert.Equal(0m, body["unappliedCredit"]!.GetValue<decimal>());
        var book = body["lateBooks"]![0]!;
        Assert.Equal(
            ["barcode", "bibliographicRecordId", "daysLate", "dueDate", "estimatedFine", "itemId", "title"],
            book.AsObject().Select(property => property.Key).Order(StringComparer.Ordinal));
        Assert.Equal(("232", "233", "2020-01-01", 2m), (book["itemId"]!.GetValue<string>(), book["bibliographicRecordId"]!.GetValue<string>(), book["dueDate"]!.GetValue<string>(), book["estimatedFine"]!.GetValue<decimal>()));
        Assert.Equal(2m, body["lateBooksEstimate"]!.GetValue<decimal>());
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task List_patron_charges_passes_the_page_and_answers_with_the_contracts_shape()
    {
        var koha = new FakeFinesGateways
        {
            Charges = new AccountPage<AccountCharge>(31, [new AccountCharge(
                153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", 232, "The Little Prince", "MO-0001", 1.5m, 1.5m)]),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/charges?page=2&pageSize=10", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "total": 31, "charges": [{ "id": "153", "date": "2026-12-11T10:08:42+08:00", "kind": "overdue", "itemId": "232",
                  "title": "The Little Prince", "barcode": "MO-0001", "amount": 1.5, "owed": 1.5, "deferred": false }] }
                """),
            body), body?.ToJsonString());
        Assert.Equal((2, 10), (koha.LastPage!.Number, koha.LastPage.Size));
    }

    [Fact]
    public async Task Pay_fines_answers_204_and_the_amount_reaches_koha()
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":5.00,"other":1}""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(5m, koha.PaidAmount);
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Theory]
    [InlineData("""{"amount":"5.00"}""", "application/json")]
    [InlineData("""[5]""", "application/json")]
    [InlineData("""{"amount":5}""", "text/plain")]
    [InlineData("""{"amount":1e400}""", "application/json")]
    public async Task Pay_fines_refuses_a_body_without_a_number_amount_without_calling_koha(string body, string contentType)
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, body, contentType);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "fines.invalid_request", "Invalid request", "The request must be a JSON object with the amount to pay.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Pay_fines_with_a_changed_amount_answers_409_naming_the_amount_owed_now()
    {
        var koha = new FakeFinesGateways { Account = new PatronAccount(6.5m, 0m, 6.5m, new Dictionary<int, decimal>()) };
        await using var factory = HostWith(koha);

        using var response = await PayAsync(factory, """{"amount":5}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "fines.amount_changed", "Amount changed", "This patron now owes 6.50. Check the charges and pay again.");
        Assert.Null(koha.PaidAmount);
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
            Charge = FinesGatewayResult<AccountCharge>.Read(new AccountCharge(
                153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", null, null, null, 1.5m, 1.5m)),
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
            Account = new PatronAccount(6.5m, 0m, 6.5m, new Dictionary<int, decimal> { [153] = 1.5m, [154] = 5m }),
            Charges = new AccountPage<AccountCharge>(1, [OwedCharge().Value!]),
            Deferrals = [new PatronDeferral(7, 153)],
        };
        await using var factory = HostWith(koha);

        using var fines = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines", Token);
        using var charges = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/fines/charges?page=1&pageSize=10", Token);

        Assert.Equal(1.5m, JsonNode.Parse(await fines.Content.ReadAsStringAsync(Token))!["deferredOwed"]!.GetValue<decimal>());
        Assert.True(JsonNode.Parse(await charges.Content.ReadAsStringAsync(Token))!["charges"]![0]!["deferred"]!.GetValue<bool>());
    }

    private static FinesGatewayResult<AccountCharge> OwedCharge() =>
        FinesGatewayResult<AccountCharge>.Read(new AccountCharge(
            153, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), "OVERDUE", null, null, null, 1.5m, 1.5m));

    private static ApiTestHostFactory HostWith(FakeFinesGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IPatronAccountGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.RemoveAll<IFineEstimateGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IPatronAccountGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.AddSingleton<IFineEstimateGateway>(koha);
            services.RemoveAll<IPatronMarkGateway>();
            services.AddSingleton<IPatronMarkGateway>(koha);
        });

    private static Task<HttpResponseMessage> PayAsync(ApiTestHostFactory factory, string body, string contentType = "application/json")
    {
        var content = new StringContent(body, Encoding.UTF8, contentType);
        return factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/fines/payment", content, Token);
    }
}
