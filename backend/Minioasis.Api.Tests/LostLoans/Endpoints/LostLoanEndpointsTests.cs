using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Api.Tests.LostLoans.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Responses;
using System.Net;
using Xunit;

namespace Minioasis.Api.Tests.LostLoans.Endpoints;

/// <summary>
/// <c>markLoanLost</c> through the real endpoint, mapper, and use case, with only the gateways replaced (TS-005). Patron 42
/// has the loan 5232 of item 232, whose title is 233 and whose price is 45.90; the test host's multiple is 2.
/// </summary>
public sealed class LostLoanEndpointsTests
{
    [Fact]
    public async Task Answers_204_without_a_body_after_the_charge_the_return_and_the_lost_status()
    {
        var host = new Host();
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(["holds 233", "charges 42 5232", "charge 42 5232 232 91.8", "return 232", "lost 233 232"], host.Lost.Calls);
    }

    [Fact]
    public async Task Rule_039_5_a_loan_that_already_has_a_lost_charge_is_not_charged_again()
    {
        var host = new Host();
        host.Lost.LostCharges = [881];
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["holds 233", "charges 42 5232", "return 232", "lost 233 232"], host.Lost.Calls);
    }

    [Fact]
    public async Task Answers_400_patrons_invalid_identifier_for_an_invalid_patron_id_without_calling_koha()
    {
        var host = new Host();
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "0", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "patrons.invalid_identifier", "Invalid patron identifier",
            "The patron identifier must be a valid positive identifier.");
        host.AssertKohaNotCalled();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_039_1_answers_400_lost_invalid_identifier_without_calling_koha(string itemId)
    {
        var host = new Host();
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", itemId);

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.BadRequest, "lost.invalid_identifier", "Invalid item identifier",
            "The item identifier must be a valid positive identifier.");
        host.AssertKohaNotCalled();
    }

    [Fact]
    public async Task Answers_404_patrons_not_found_for_a_patron_that_koha_does_not_have()
    {
        var host = new Host();
        host.Loans.Patron = null;
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "77", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "patrons.not_found", "Patron not found", "No patron was found with identifier 77.");
        Assert.Empty(host.Lost.Calls);
    }

    [Fact]
    public async Task Rule_039_2_answers_404_lost_not_on_loan_and_writes_nothing()
    {
        var host = new Host();
        host.Loans.Loans = [FakeLoanGateways.Loan(300, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", price: 9m)];
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.NotFound, "lost.not_on_loan", "Not on loan", "This book is not on loan to this patron.");
        Assert.Empty(host.Lost.Calls);
    }

    [Fact]
    public async Task Rule_039_3_answers_409_lost_no_price_and_writes_nothing()
    {
        var host = new Host();
        host.Loans.Loans = [FakeLoanGateways.Loan(232, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", price: null)];
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "lost.no_price", "No price", "This copy has no price. Add its price on the title's page first.");
        Assert.Empty(host.Lost.Calls);
    }

    [Fact]
    public async Task Rule_039_4_answers_409_lost_reserved_and_writes_nothing()
    {
        var host = new Host();
        host.Lost.Holds = [new TitleHold(null, Suspended: false)];
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "lost.reserved", "Reserved",
            "Another patron is waiting for a copy of this title, so this book cannot be marked lost now. Tell the maintainer.");
        Assert.Equal(["holds 233"], host.Lost.Calls);
    }

    [Theory]
    [InlineData("charge", new[] { "holds 233", "charges 42 5232", "charge 42 5232 232 91.8" })]
    [InlineData("return", new[] { "holds 233", "charges 42 5232", "charge 42 5232 232 91.8", "return 232" })]
    [InlineData("lost", new[] { "holds 233", "charges 42 5232", "charge 42 5232 232 91.8", "return 232", "lost 233 232" })]
    public async Task Rule_039_5_a_failure_of_koha_at_a_write_stops_the_sequence_and_answers_the_masked_503(string failing, string[] expected)
    {
        var host = new Host();
        host.Lost.FailingCall = failing;
        host.Lost.Failure = KohaFailure.Unavailable();
        await using var factory = host.Start();

        using var response = await MarkLostAsync(factory, "42", "232");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(expected, host.Lost.Calls);
    }

    [Fact]
    public async Task Refuses_a_request_without_a_staff_token_and_calls_no_koha()
    {
        var host = new Host();
        await using var factory = host.Start();

        using var response = await factory.CreateClient().PostAsync("/api/v1/patrons/42/loans/232/lost", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        host.AssertKohaNotCalled();
    }

    private static Task<HttpResponseMessage> MarkLostAsync(ApiTestHostFactory factory, string id, string itemId) =>
        factory.CreateStaffClient().PostAsync($"/api/v1/patrons/{id}/loans/{itemId}/lost", null, TestContext.Current.CancellationToken);

    private sealed class Host
    {
        public FakeLoanGateways Loans
        {
            get;
        } = new()
        {
            Loans = [FakeLoanGateways.Loan(232, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", price: 45.9m)],
        };

        public FakeLostLoanGateway Lost { get; } = new();

        public ApiTestHostFactory Start() =>
            new(services =>
            {
                services.RemoveAll<IGetPatronGateway>();
                services.RemoveAll<IListPatronLoansGateway>();
                services.RemoveAll<ILostLoanGateway>();
                services.AddSingleton<IGetPatronGateway>(Loans);
                services.AddSingleton<IListPatronLoansGateway>(Loans);
                services.AddSingleton<ILostLoanGateway>(Lost);
            });

        public void AssertKohaNotCalled()
        {
            Assert.Equal(0, Loans.Calls);
            Assert.Empty(Lost.Calls);
        }
    }
}
