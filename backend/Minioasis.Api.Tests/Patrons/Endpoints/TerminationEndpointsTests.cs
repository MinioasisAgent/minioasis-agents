using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Fines.TestDoubles;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Abstractions;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

/// <summary>
/// <c>terminatePatron</c> of brief 030 through the real endpoint, mapper, and use case, with only the gateways replaced
/// and today fixed at 2026-12-12 (TS-005).
/// </summary>
public sealed class TerminationEndpointsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deposit_withdrawn_answers_200_with_the_recorded_payment_after_the_attribute()
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5.00,"held":0}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson("""{"payment":"recorded","stoppedAt":null}""", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], koha.Marks);
        Assert.Equal(5m, koha.PaidAmount);
    }

    [Fact]
    public async Task Rules_broken_answers_200_without_a_payment()
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"rules_broken","owed":5,"held":0,"explanation":"Damaged a book"}""");

        AssertJson("""{"payment":"none","stoppedAt":null}""", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(["terminate 2026-12-12 RulesBroken [Damaged a book]"], koha.Marks);
        Assert.Null(koha.PaidAmount);
    }

    [Fact]
    public async Task Deposit_donated_answers_200_and_passes_the_amount_on_to_the_attribute_and_the_entries()
    {
        var koha = new FakeFinesGateways { Held = 50m };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_donated","owed":5,"held":50,"donated":45.00,"explanation":null}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson("""{"payment":"none","stoppedAt":null}""", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(["terminate 2026-12-12 DepositDonated [45.00]"], koha.Marks);
        Assert.Equal(["charge DONATION 45", "take 50 from the deposit for 153,458"], koha.Entries);
    }

    [Fact]
    public async Task A_donated_amount_above_the_deposit_held_minus_the_amount_owed_answers_400_without_a_write()
    {
        var koha = new FakeFinesGateways { Held = 50m };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_donated","owed":5,"held":50,"donated":45.01}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!["code"]!.GetValue<string>());
        Assert.Empty(koha.Marks);
        Assert.Null(koha.PaidAmount);
    }

    [Fact]
    public async Task A_failed_payment_answers_200_and_names_the_step()
    {
        var koha = new FakeFinesGateways { PayFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5,"held":0}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson("""{"payment":"not_confirmed","stoppedAt":"payment"}""", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Brief_060_a_failed_deposit_entry_answers_200_and_names_the_step_deposit()
    {
        var koha = new FakeFinesGateways { Held = 50m, TakeFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5,"held":50}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJson("""{"payment":"none","stoppedAt":"deposit"}""", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(["charge DEPOSIT_OUT 45", "take 50 from the deposit for 153,458"], koha.Entries);
    }

    [Fact]
    public async Task Brief_060_a_changed_deposit_held_answers_409_deposits_changed()
    {
        var koha = new FakeFinesGateways { Held = 50m };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5,"held":49.99}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "deposits.changed", "The deposit has changed", "Check the new amounts.");
        Assert.Empty(koha.Marks);
    }

    [Fact]
    public async Task A_failed_attribute_is_masked_and_nothing_is_paid()
    {
        var koha = new FakeFinesGateways { MarkFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5,"held":0}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Null(koha.PaidAmount);
    }

    [Fact]
    public async Task A_changed_amount_owed_answers_409_owed_changed()
    {
        var koha = new FakeFinesGateways { Account = new PatronAccount(5.01m, 0m, 5.01m, []) };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"deposit_withdrawn","owed":5,"held":0}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "patrons.owed_changed", "The amount owed has changed", "Check the new amounts.");
        Assert.Empty(koha.Marks);
    }

    [Fact]
    public async Task A_patron_with_a_loan_answers_409_loans_or_reservations()
    {
        var koha = new FakeFinesGateways { Loans = [FakeFinesGateways.Loan(232, "2027-01-01T23:59:00+08:00")] };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"rules_broken","owed":5,"held":0,"explanation":"Damaged a book"}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "patrons.loans_or_reservations", "Books on loan or reservations",
            "Check in the patron's books and cancel the reservations first.");
        Assert.Empty(koha.Marks);
    }

    [Fact]
    public async Task A_terminated_patron_answers_409_terminated()
    {
        var koha = new FakeFinesGateways { Termination = new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) };
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, """{"reason":"rules_broken","owed":5,"held":0,"explanation":"Damaged a book"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "patrons.terminated", "Patron terminated", "This patron has been terminated.");
    }

    [Theory]
    [InlineData("""{"reason":"withdrawn","owed":5,"held":0}""", "application/json")]
    [InlineData("""{"reason":"rules_broken"}""", "application/json")]
    [InlineData("""{"reason":"rules_broken","owed":5,"explanation":"Damaged a book"}""", "application/json")]
    [InlineData("""{"reason":"rules_broken","owed":5,"held":0}""", "application/json")]
    [InlineData("""{"reason":"rules_broken","owed":5,"held":0,"explanation":"  "}""", "application/json")]
    [InlineData("""{"reason":"deposit_donated","owed":5,"held":0}""", "application/json")]
    [InlineData("""{"reason":"deposit_withdrawn","owed":5,"held":0,"explanation":"Damaged a book"}""", "application/json")]
    public async Task An_invalid_body_answers_400_without_calling_koha(string body, string contentType)
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        using var response = await TerminateAsync(factory, body, contentType);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", JsonNode.Parse(await response.Content.ReadAsStringAsync(Token))!["code"]!.GetValue<string>());
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"reason":"rules_broken","owed":5,"held":0,"explanation":"Damaged a book"}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync("/api/v1/patrons/42/termination", content, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    private static void AssertJson(string expected, string actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)), actual);

    private static ApiTestHostFactory HostWith(FakeFinesGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IPatronAccountGateway>();
            services.RemoveAll<IListPatronLoansGateway>();
            services.RemoveAll<IListPatronReservationsGateway>();
            services.RemoveAll<IPatronMarkGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IPatronAccountGateway>(koha);
            services.AddSingleton<IListPatronLoansGateway>(koha);
            services.AddSingleton<IListPatronReservationsGateway>(koha);
            services.AddSingleton<IPatronMarkGateway>(koha);
            services.RemoveAll<LibraryCalendar>();
            services.AddSingleton(PatronCalendars.December12);
        });

    private static Task<HttpResponseMessage> TerminateAsync(ApiTestHostFactory factory, string body, string contentType = "application/json")
    {
        var content = new StringContent(body, Encoding.UTF8, contentType);
        return factory.CreateStaffClient().PostAsync("/api/v1/patrons/42/termination", content, Token);
    }
}
