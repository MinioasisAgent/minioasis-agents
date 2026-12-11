using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class WaiveChargeUseCaseTests
{
    [Fact]
    public async Task Rule_5_reads_the_charge_then_the_account_and_sends_one_waiver_of_the_amount_owed()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 1.25m) };

        var result = await ExecuteAsync(account, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(["charge", "account", "waive"], account.Calls);
        Assert.Equal(153, account.LastChargeId!.Value);
        Assert.Equal(1.25m, account.WrittenAmount);
    }

    [Fact]
    public async Task Rule_5_a_part_paid_charge_is_waived_for_what_it_still_owes_not_its_full_amount()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FinesGatewayResult<AccountCharge>.Read(FakePatronAccountGateway.ChargeOf("OVERDUE", 5m, 1.75m)),
        };

        var result = await ExecuteAsync(account, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(1.75m, account.WrittenAmount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("2147483648")]
    public async Task An_invalid_charge_number_is_refused_without_koha(string? chargeId)
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", chargeId);

        AssertError(result, FineErrorDefinitions.InvalidIdentifier);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Rule_5_a_charge_that_koha_does_not_find_for_the_patron_is_not_found_and_nothing_is_written()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FinesGatewayResult<AccountCharge>.Failed(FinesGatewayOutcome.ChargeNotFound),
            Account = Credit(0.5m),
        };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.ChargeNotFound);
        Assert.Equal(["charge"], account.Calls);
    }

    [Fact]
    public async Task Rule_5_a_settled_charge_is_refused_without_a_write()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 0m) };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.AlreadySettled);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rules_2_and_3_unapplied_credit_is_refused_before_the_settled_charge()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 0m), Account = Credit(2m) };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
        Assert.Equal("2.00", result.Error!.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_1_a_staff_patron_is_not_found_before_the_charge_is_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", "153", staff: true);

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task A_failed_waiver_is_a_koha_failure()
    {
        var account = new FakePatronAccountGateway { WriteOutcome = FinesGatewayOutcome.Unavailable };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, KohaErrorDefinitions.Unavailable);
    }

    private static FinesGatewayResult<AccountCharge> Charge(decimal owed) =>
        FinesGatewayResult<AccountCharge>.Read(FakePatronAccountGateway.ChargeOf("OVERDUE", 1.25m, owed));

    private static FinesGatewayResult<PatronAccount> Credit(decimal credit) =>
        FinesGatewayResult<PatronAccount>.Read(new PatronAccount(1.25m, credit));

    private static void AssertError(ApplicationResult<FinesRecordedResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error!.Definition);
        Assert.Equal(FineOperationNames.Waive, result.Error.Operation);
    }

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string id,
        string? chargeId,
        bool staff = false) =>
        new WaiveChargeUseCase(new FinesPatronReader(FinesPatrons.Patron(staff ? "S" : "M3"), FinesPatrons.Categories()), account)
            .ExecuteAsync(new WaiveChargeRequest(id, chargeId), TestContext.Current.CancellationToken);
}
