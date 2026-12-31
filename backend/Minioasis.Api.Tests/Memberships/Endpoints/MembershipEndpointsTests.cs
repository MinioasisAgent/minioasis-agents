using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Memberships.TestDoubles;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Memberships.Endpoints;

/// <summary>
/// The routes of brief 029 through the real endpoints, mappers, and use cases, with only the gateways replaced and
/// today fixed at 12/12/2026 (TS-005).
/// </summary>
public sealed class MembershipEndpointsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_upgrade_options_answers_with_the_contracts_shape_and_the_route_value_reaches_the_gateway()
    {
        var koha = new FakeMembershipGateways();
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "unavailableBecause": null, "bookedPatronTypeId": null, "bookedFrom": null, "options": [{
                  "patronTypeId": "PLAT", "patronTypeName": "Platinum", "daysLeft": 200, "currentFee": 100, "currentDays": 365,
                  "credit": 54.79, "newFee": 150, "newDays": 365, "newTypeCost": 82.19, "amount": 27.40,
                  "expiryDate": "2027-06-29", "expiryChanges": false, "depositDifference": 0 }] }
                """),
            body), body?.ToJsonString());
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Fact]
    public async Task List_upgrade_options_shows_the_fee_paid_as_the_current_fee()
    {
        var koha = new FakeMembershipGateways
        {
            Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), null, PaidFee: new StoredPaidFee(501, new PaidFee("GOLD", 80m))),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);

        var option = Assert.Single(JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!["options"]!.AsArray())!;
        Assert.Equal((80m, 43.84m, 38.35m), (
            option["currentFee"]!.GetValue<decimal>(),
            option["credit"]!.GetValue<decimal>(),
            option["amount"]!.GetValue<decimal>()));
    }

    [Fact]
    public async Task List_upgrade_options_of_a_patron_with_a_booked_type_names_the_reason_and_the_type()
    {
        var koha = new FakeMembershipGateways
        {
            Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), new StoredBooking(998, "PLAT", new DateOnly(2027, 6, 30))),
        };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("type_booked", "PLAT", "2027-06-30"), (
            body["unavailableBecause"]!.GetValue<string>(),
            body["bookedPatronTypeId"]!.GetValue<string>(),
            body["bookedFrom"]!.GetValue<string>()));
        Assert.Empty(body["options"]!.AsArray());
    }

    [Fact]
    public async Task Upgrade_answers_200_with_the_contracts_shape_after_the_three_writes()
    {
        var koha = new FakeMembershipGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "patronTypeId": "PLAT", "expiryDate": "2027-06-29", "amount": 27.40, "payment": "recorded", "stoppedAt": null }"""),
            body), body?.ToJsonString());
        Assert.Equal(["read", "charge UPGRADE 27.40 [200 days left: 82.19 \u2212 54.79]", "update PLAT ", "pay 27.40 for 458", "save fee PLAT 150"], koha.Calls);
    }

    [Fact]
    public async Task Upgrade_whose_fee_paid_could_not_be_saved_answers_as_if_it_had_been_saved()
    {
        var koha = new FakeMembershipGateways { SaveFeeFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "patronTypeId": "PLAT", "expiryDate": "2027-06-29", "amount": 27.40, "payment": "recorded", "stoppedAt": null }"""),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task Upgrade_that_stops_after_the_charge_answers_200_with_the_step()
    {
        var koha = new FakeMembershipGateways { UpdateFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "patron_type"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Upgrade_that_stops_at_the_payment_answers_200_with_the_step()
    {
        var koha = new FakeMembershipGateways();
        koha.Account.PayFailure = KohaFailure.Unavailable();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "payment"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task List_upgrade_options_of_an_expired_membership_names_the_reason()
    {
        var koha = new FakeMembershipGateways { Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2026, 12, 1), null) };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal("expired", body["unavailableBecause"]!.GetValue<string>());
        Assert.Empty(body["options"]!.AsArray());
    }

    [Fact]
    public async Task List_upgrade_options_of_a_terminated_patron_names_the_reason_terminated()
    {
        var koha = new FakeMembershipGateways { Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), null, TerminationId: 990) };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal("terminated", body["unavailableBecause"]!.GetValue<string>());
        Assert.Empty(body["options"]!.AsArray());
    }

    [Fact]
    public async Task Rule_030_9_a_rejoin_starts_today_and_ends_the_termination_and_a_failed_end_names_the_step_termination()
    {
        var koha = new FakeMembershipGateways { Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2027, 6, 29), null, TerminationId: 990) };
        await using var factory = HostWith(koha);
        using var options = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/renewal-options", Token);
        var gold = JsonNode.Parse(await options.Content.ReadAsStringAsync(Token))!["options"]!.AsArray()
            .Single(option => option!["patronTypeId"]!.GetValue<string>() == "GOLD")!;
        Assert.Equal("2026-12-12", gold["start"]!.GetValue<string>());
        const string request = """{"patronTypeId":"GOLD","amount":100,"depositDifference":0,"expiryDate":"2027-06-29"}""";

        using var rejoined = await PostAsync(factory, "renewal", request);

        Assert.Equal(HttpStatusCode.OK, rejoined.StatusCode);
        Assert.Contains("remove 990", koha.Calls);
        Assert.Null(JsonNode.Parse(await rejoined.Content.ReadAsStringAsync(Token))!["stoppedAt"]);

        koha.RemoveFailure = KohaFailure.Unavailable();
        using var stopped = await PostAsync(factory, "renewal", request);

        var body = JsonNode.Parse(await stopped.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "termination"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Upgrade_of_an_expired_membership_answers_409_membership_expired()
    {
        var koha = new FakeMembershipGateways { Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2026, 12, 1), null) };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0,"expiryDate":"2026-12-01"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "membership.expired", "Membership expired", "The membership has expired. Use Renew membership.");
        Assert.Equal(["read"], koha.Calls);
    }

    [Fact]
    public async Task Upgrade_to_a_cheaper_type_answers_409_membership_not_an_upgrade()
    {
        var koha = new FakeMembershipGateways { Membership = new("Tan", "MAIN", "PLAT", new DateOnly(2027, 6, 29), null) };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"GOLD","amount":0,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "membership.not_an_upgrade", "Not an upgrade",
            "Choose a dearer type of the same length, or a yearly type for a monthly membership.");
        Assert.Equal(["read"], koha.Calls);
    }

    [Fact]
    public async Task Upgrade_whose_credit_exceeds_the_new_fee_answers_409_membership_credit_exceeds_fee()
    {
        var koha = new FakeMembershipGateways
        {
            Types =
            [
                new("MONTH", "Monthly", 60m, IsStaff: false, MembershipMonths: 1),
                new("GOLD", "Gold", 50m, IsStaff: false, MembershipMonths: 12),
            ],
            Membership = new("Tan", "MAIN", "MONTH", new DateOnly(2027, 1, 10), null),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"GOLD","amount":0,"depositDifference":0,"expiryDate":"2027-01-10"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "membership.credit_exceeds_fee", "Upgrade not possible",
            "The credit is larger than the fee of the new type.");
        Assert.Equal(["read"], koha.Calls);
    }

    [Fact]
    public async Task Upgrade_with_a_changed_amount_answers_409_membership_changed()
    {
        await using var factory = HostWith(new FakeMembershipGateways());

        using var response = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.39,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "membership.changed", "The membership has changed", "The membership has changed. Check the new calculation.");
    }

    [Theory]
    [InlineData("""{"patronTypeId":"PLAT","amount":27.40,"depositDifference":0}""", "application/json")]
    [InlineData("""{"patronTypeId":"PLAT","amount":27.40,"expiryDate":"2027-06-29"}""", "application/json")]
    public async Task Upgrade_with_an_invalid_body_answers_400_without_calling_koha(string json, string contentType)
    {
        var koha = new FakeMembershipGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "upgrade", json, contentType);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task List_renewal_options_answers_with_the_contracts_shape()
    {
        await using var factory = HostWith(new FakeMembershipGateways());

        using var response = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/renewal-options", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "lastTermPatronTypeId": "GOLD", "options": [
                  { "patronTypeId": "GOLD", "patronTypeName": "Gold", "start": "2027-06-30", "end": "2028-06-28", "fee": 100, "typeChangesOn": null, "depositDifference": 0 },
                  { "patronTypeId": "PLAT", "patronTypeName": "Platinum", "start": "2027-06-30", "end": "2028-06-28", "fee": 150, "typeChangesOn": "2027-06-30", "depositDifference": 0 }
                ] }
                """),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task Renewal_with_another_type_answers_200_with_the_booked_type()
    {
        var koha = new FakeMembershipGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "renewal", """{"patronTypeId":"PLAT","amount":150,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "expiryDate": "2028-06-28", "nextPatronTypeId": "PLAT", "nextPatronTypeFrom": "2027-06-30", "fee": 150,
                  "payment": "recorded", "stoppedAt": null }
                """),
            body), body?.ToJsonString());
        Assert.Equal(["read", "charge ACCOUNT_RENEW 150", "book PLAT 2027-06-30", "update GOLD 2028-06-28", "pay 150 for 458", "save fee PLAT 150"], koha.Calls);
    }

    /// <summary>The patron holds 50, and the dearer type has a deposit of 80.</summary>
    [Fact]
    public async Task Brief_060_the_deposit_difference_is_shown_sent_back_and_recorded_and_another_one_answers_409_membership_changed()
    {
        var koha = WithDeposits(platinum: 80);
        await using var factory = HostWith(koha);

        using var options = await factory.CreateStaffClient().GetAsync("/api/v1/patrons/42/membership/upgrade-options", Token);
        using var changed = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":29.99,"expiryDate":"2027-06-29"}""");
        using var upgraded = await PostAsync(factory, "upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":30,"expiryDate":"2027-06-29"}""");

        Assert.Equal(30m, JsonNode.Parse(await options.Content.ReadAsStringAsync(Token))!["options"]![0]!["depositDifference"]!.GetValue<decimal>());
        await ProblemAssert.HasShapeAsync(
            changed, HttpStatusCode.Conflict, "membership.changed", "The membership has changed", "The membership has changed. Check the new calculation.");
        Assert.Equal(HttpStatusCode.OK, upgraded.StatusCode);
        Assert.Equal(["charge DEPOSIT 30", "pay 57.40 for 458,459"], koha.Calls.Where(call => call.StartsWith("charge DEPOSIT", StringComparison.Ordinal) || call.StartsWith("pay", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("upgrade", """{"patronTypeId":"PLAT","amount":27.40,"depositDifference":-20,"expiryDate":"2027-06-29"}""")]
    [InlineData("renewal", """{"patronTypeId":"PLAT","amount":150,"depositDifference":-20,"expiryDate":"2027-06-29"}""")]
    public async Task Brief_060_a_change_that_stops_at_the_hand_back_answers_200_with_the_step_deposit(string action, string request)
    {
        var koha = WithDeposits(platinum: 30);
        koha.Account.TakeFailure = KohaFailure.Unavailable();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, action, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("recorded", "deposit"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
        Assert.Equal(["charge DEPOSIT_OUT 20", "take 20 from the deposit for 459"], koha.Calls.TakeLast(2));
    }

    [Theory]
    [InlineData("upgrade")]
    [InlineData("renewal")]
    public async Task Brief_060_an_unfinished_or_unpaid_deposit_answers_409(string action)
    {
        var koha = new FakeMembershipGateways();
        await using var factory = HostWith(koha);
        const string request = """{"patronTypeId":"PLAT","amount":150,"depositDifference":0,"expiryDate":"2027-06-29"}""";

        koha.Account.UnpaidDeposit = 50m;
        using var unpaid = await PostAsync(factory, action, request);
        koha.Account.WaitingHandBack = 20m;
        using var unfinished = await PostAsync(factory, action, request);

        await ProblemAssert.HasShapeAsync(
            unpaid, HttpStatusCode.Conflict, "deposits.unpaid", "Deposit not paid", "Take payment of the deposit on the Fines tab first.");
        await ProblemAssert.HasShapeAsync(
            unfinished, HttpStatusCode.Conflict, "deposits.unfinished", "Deposit not finished",
            "A deposit movement was not finished. Press Finish on the Fines tab first.");
        Assert.All(koha.Calls, call => Assert.Equal("read", call));
    }

    [Fact]
    public async Task Renewal_that_stops_at_the_booking_answers_200_with_the_step_next_type()
    {
        var koha = new FakeMembershipGateways { BookFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "renewal", """{"patronTypeId":"PLAT","amount":150,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "next_type"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Renewal_that_stops_at_the_expiration_date_answers_200_with_the_step_membership()
    {
        var koha = new FakeMembershipGateways { UpdateFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "renewal", """{"patronTypeId":"GOLD","amount":100,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "membership"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Renewal_that_stops_at_the_payment_answers_200_with_the_step_payment()
    {
        var koha = new FakeMembershipGateways();
        koha.Account.PayFailure = KohaFailure.Unavailable();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "renewal", """{"patronTypeId":"GOLD","amount":100,"depositDifference":0,"expiryDate":"2027-06-29"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!;
        Assert.Equal(("not_confirmed", "payment"), (body["payment"]!.GetValue<string>(), body["stoppedAt"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Renewal_with_another_type_than_the_booked_one_answers_409_naming_the_type_and_its_day()
    {
        var koha = new FakeMembershipGateways
        {
            Membership = new("Tan", "MAIN", "GOLD", new DateOnly(2028, 6, 28), new StoredBooking(998, "PLAT", new DateOnly(2027, 6, 30))),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "renewal", """{"patronTypeId":"GOLD","amount":100,"depositDifference":0,"expiryDate":"2028-06-28"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "membership.type_booked", "Another type is booked", "Platinum is booked from 30/06/2027.");
        Assert.Equal(["read"], koha.Calls);
    }

    [Fact]
    public async Task An_invalid_patron_number_answers_400_on_every_route()
    {
        await using var factory = HostWith(new FakeMembershipGateways());
        var client = factory.CreateStaffClient();

        using var upgradeOptions = await client.GetAsync("/api/v1/patrons/0/membership/upgrade-options", Token);
        using var renewalOptions = await client.GetAsync("/api/v1/patrons/abc/membership/renewal-options", Token);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (upgradeOptions.StatusCode, renewalOptions.StatusCode));
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_koha_gateway_and_the_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.Equal("KohaMembershipAdapter", services.GetRequiredService<IMembershipGateway>().GetType().Name);
        Assert.Equal("ListUpgradeOptionsUseCase", services.GetRequiredService<ListUpgradeOptionsUseCase>().GetType().Name);
        Assert.Equal("UpgradeMembershipUseCase", services.GetRequiredService<UpgradeMembershipUseCase>().GetType().Name);
        Assert.Equal("ListRenewalOptionsUseCase", services.GetRequiredService<ListRenewalOptionsUseCase>().GetType().Name);
        Assert.Equal("RenewMembershipUseCase", services.GetRequiredService<RenewMembershipUseCase>().GetType().Name);
    }

    /// <summary>Koha with a patron who holds 50, the deposit of GOLD, and with the deposit of PLAT given.</summary>
    private static FakeMembershipGateways WithDeposits(int platinum)
    {
        var koha = new FakeMembershipGateways
        {
            Types =
            [
                new PatronCategory("GOLD", "Gold", 100m, IsStaff: false, MembershipMonths: 12, Deposit: 50),
                new PatronCategory("PLAT", "Platinum", 150m, IsStaff: false, MembershipMonths: 12, Deposit: platinum),
            ],
        };
        koha.Account.Held = 50m;
        return koha;
    }

    private static ApiTestHostFactory HostWith(FakeMembershipGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IMembershipGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IMembershipGateway>(koha);
            services.RemoveAll<IPatronAccountGateway>();
            services.AddSingleton<IPatronAccountGateway>(koha.Account);
            services.RemoveAll<LibraryCalendar>();
            services.AddSingleton(PatronCalendars.December12);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string action, string body, string contentType = "application/json")
    {
        var content = new StringContent(body, Encoding.UTF8, contentType);
        return factory.CreateStaffClient().PostAsync($"/api/v1/patrons/42/membership/{action}", content, Token);
    }
}
