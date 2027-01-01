using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Fines.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Deposits.Endpoints;

/// <summary>
/// The routes of brief 060 through the real endpoints, mappers, and use cases, with only the gateways replaced
/// (TS-005).
/// </summary>
public sealed class DepositEndpointsTests
{
    private const string Settlement = "/api/v1/patrons/42/deposit/settlement";
    private const string Completion = "/api/v1/patrons/42/deposit/completion";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(30, "20.00", "charge DEPOSIT 20.00", "pay 20.00 for 458")]
    [InlineData(80, "-30", "charge DEPOSIT_OUT 30", "take 30 from the deposit for 458")]
    public async Task Settle_deposit_answers_204_after_both_entries(int held, string difference, string charge, string credit)
    {
        var koha = new FakeFinesGateways { Deposit = 50, Held = held };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, Settlement, $$"""{"difference":{{difference}}}""");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([charge, credit], koha.Entries);
        Assert.Equal(42, koha.LastPatronId!.Value);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"difference":null}""")]
    [InlineData("""{"difference":"20"}""")]
    [InlineData("""{"difference":20.001}""")]
    [InlineData("""{"difference":20,"other":1}""")]
    public async Task Settle_deposit_with_an_invalid_body_answers_400_without_calling_koha(string body)
    {
        var koha = new FakeFinesGateways { Deposit = 50, Held = 30m };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, Settlement, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Settle_deposit_with_another_difference_answers_409_deposits_changed()
    {
        var koha = new FakeFinesGateways { Deposit = 50, Held = 30m };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, Settlement, """{"difference":50}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "deposits.changed", "The deposit has changed", "Check the new amounts.");
        Assert.Empty(koha.Entries);
    }

    [Fact]
    public async Task A_failed_write_of_settle_deposit_is_masked()
    {
        var koha = new FakeFinesGateways { Deposit = 50, PayFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, Settlement, """{"difference":50}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Finish_deposit_answers_204_without_a_body_after_the_missing_credit()
    {
        var koha = new FakeFinesGateways { Deposit = 50, Held = 80m, WaitingHandBack = 30m };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().PostAsync(Completion, content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["take 30 from the deposit for 91"], koha.Entries);
    }

    [Fact]
    public async Task Finish_deposit_with_nothing_to_finish_answers_409_and_with_unapplied_credit_names_its_amount()
    {
        var koha = new FakeFinesGateways { Deposit = 50, Held = 50m };
        await using var factory = HostWith(koha);

        using var nothing = await factory.CreateStaffClient().PostAsync(Completion, content: null, Token);
        koha.Account = new PatronAccount(30m, 30m, 0m, []);
        using var unapplied = await factory.CreateStaffClient().PostAsync(Completion, content: null, Token);

        await ProblemAssert.HasShapeAsync(
            nothing, HttpStatusCode.Conflict, "deposits.nothing_to_finish", "Nothing to finish", "Every deposit movement is complete.");
        Assert.Equal(HttpStatusCode.Conflict, unapplied.StatusCode);
        Assert.Contains("\"code\":\"fines.unapplied_credit\"", await unapplied.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Empty(koha.Entries);
    }

    [Fact]
    public async Task Finish_deposit_with_more_waiting_than_the_deposit_held_answers_409_deposits_cannot_finish()
    {
        var koha = new FakeFinesGateways { Held = 0m, WaitingHandBack = 50m, Termination = new PatronTermination(new DateOnly(2026, 12, 12), TerminationReason.DepositWithdrawn) };
        await using var factory = HostWith(koha);

        using var response = await factory.CreateStaffClient().PostAsync(Completion, content: null, Token);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "deposits.cannot_finish",
            "Cannot be finished",
            "The unfinished deposit entries are more than the deposit held. Press Correct on the entry that was recorded twice. If it has no Correct button, tell the maintainer.");
        Assert.Empty(koha.Entries);
    }

    [Fact]
    public async Task Both_routes_refuse_an_invalid_patron_number_and_a_request_without_staff_sign_in()
    {
        var koha = new FakeFinesGateways();
        await using var factory = HostWith(koha);

        foreach (var route in new[] { Settlement, Completion })
        {
            using var invalid = await PostAsync(factory, route.Replace("42", "0", StringComparison.Ordinal), """{"difference":50}""");
            using var content = new StringContent("""{"difference":50}""", Encoding.UTF8, "application/json");
            using var anonymous = await factory.CreateClient().PostAsync(route, content, Token);

            Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized), (invalid.StatusCode, anonymous.StatusCode));
        }

        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task The_unmodified_host_resolves_the_use_cases()
    {
        await using var factory = new ApiTestHostFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SettleDepositUseCase>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<FinishDepositUseCase>());
        Assert.Equal("KohaPatronAccountAdapter", scope.ServiceProvider.GetRequiredService<IPatronAccountGateway>().GetType().Name);
    }

    private static ApiTestHostFactory HostWith(FakeFinesGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IGetPatronGateway>();
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<IPatronAccountGateway>();
            services.AddSingleton<IGetPatronGateway>(koha);
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<IPatronAccountGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string route, string body) =>
        factory.CreateStaffClient().PostAsync(route, new StringContent(body, Encoding.UTF8, "application/json"), Token);
}
