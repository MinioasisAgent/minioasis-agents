using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class GetPatronFinesUseCaseTests
{
    [Fact]
    public async Task Rule_022_2_returns_the_amount_owed_and_the_unapplied_credit_rounded_from_one_read_of_the_account()
    {
        var account = new FakePatronAccountGateway { Account = Read(FakePatronAccountGateway.AccountOf(5.005m, 0.333m)) };

        var result = await ExecuteAsync(account);

        Assert.True(result.IsSuccess);
        Assert.Equal((5.01m, 0.33m), (result.Value.Owed, result.Value.UnappliedCredit));
        Assert.Equal(["account"], account.Calls);
    }

    [Fact]
    public async Task Rule_037_2_payable_leaves_out_the_fines_of_books_still_on_loan_and_owed_keeps_them()
    {
        var account = new FakePatronAccountGateway
        {
            Account = Read(FakePatronAccountGateway.AccountOf(
                9.5m,
                0m,
                owedCharges:
                [
                    new OwedCharge(153, 4m, "UNRETURNED", 71),
                    new OwedCharge(154, 1.255m, "UNRETURNED", null),
                    new OwedCharge(155, 2m, "RETURNED", null),
                    new OwedCharge(156, 2.245m, null, null),
                ])),
        };

        var result = await ExecuteAsync(account);

        Assert.Equal(9.5m, result.Value!.Owed);
        Assert.Equal(5.5m, result.Value.Payable);
    }

    [Fact]
    public async Task Rule_037_2_payable_is_0_when_only_fines_of_books_still_on_loan_are_owed()
    {
        var account = new FakePatronAccountGateway
        {
            Account = Read(FakePatronAccountGateway.AccountOf(4m, 0m, owedCharges: [new OwedCharge(153, 4m, "UNRETURNED", 71)])),
        };

        var result = await ExecuteAsync(account);

        Assert.Equal((4m, 0m), (result.Value!.Owed, result.Value.Payable));
    }

    [Fact]
    public async Task Rule_022_1_a_staff_patron_is_not_found_and_nothing_else_is_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, category: "S");

        Assert.Equal(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Koha_unavailable_for_the_account_is_a_koha_failure()
    {
        var account = new FakePatronAccountGateway { Account = FinesGatewayResult<PatronAccount>.Failed(FinesGatewayOutcome.Unavailable) };

        var result = await ExecuteAsync(account);

        Assert.Equal(KohaErrorDefinitions.Unavailable, result.Error!.Definition);
        Assert.Equal(FineOperationNames.Get, result.Error.Operation);
    }

    [Fact]
    public async Task Step_030_7_deferred_owed_sums_what_the_deferred_charges_still_owe_and_ignores_settled_and_foreign_charges()
    {
        var account = new FakePatronAccountGateway
        {
            Account = Read(FakePatronAccountGateway.AccountOf(
                6.5m,
                0m,
                owedCharges: [new OwedCharge(153, 1.255m, null, null), new OwedCharge(154, 2m, null, null), new OwedCharge(155, 3.245m, "UNRETURNED", 71)])),
        };

        var result = await ExecuteAsync(account, deferrals: [new(7, 153), new(8, 153), new(9, 155), new(10, 999)]);

        Assert.Equal(4.5m, result.Value!.DeferredOwed);
        Assert.Equal(6.5m, result.Value.Owed);
    }

    private static FinesGatewayResult<PatronAccount> Read(PatronAccount account) => FinesGatewayResult<PatronAccount>.Read(account);

    private static Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string category = "M3",
        IReadOnlyList<PatronDeferral>? deferrals = null) =>
        new GetPatronFinesUseCase(
                new FinesPatronReader(FinesPatrons.Patron(category, deferrals), FinesPatrons.Categories()),
                account)
            .ExecuteAsync(new GetPatronFinesRequest("42"), TestContext.Current.CancellationToken);
}
