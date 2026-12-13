using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class PayFinesUseCaseTests
{
    [Fact]
    public async Task Rule_4_reads_the_account_and_sends_one_payment_of_the_amount_owed()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 5m) };

        var result = await ExecuteAsync(account, "42", 5.00m);

        Assert.True(result.IsSuccess);
        Assert.Equal(["account", "pay"], account.Calls);
        Assert.Equal(42, account.LastPatronId!.Value);
        Assert.Equal(5m, account.WrittenAmount);
    }

    [Fact]
    public async Task Rule_4_compares_in_cents_after_rounding_the_amount_owed()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 4.999999m) };

        var result = await ExecuteAsync(account, "42", 5m);

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, account.WrittenAmount);
    }

    [Fact]
    public async Task Rule_4_nothing_owed_is_refused_without_a_write()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 0m) };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, FineErrorDefinitions.NothingOwed);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_4_a_changed_amount_is_refused_with_the_amount_owed_now_and_without_a_write()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 6.5m) };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, FineErrorDefinitions.AmountChanged);
        Assert.Equal("6.50", result.Error!.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rules_2_and_3_unapplied_credit_is_refused_before_the_amount_is_compared()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 0m, credit: 0.5m) };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
        Assert.Equal("0.50", result.Error!.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    public static TheoryData<decimal?> InvalidAmounts => new() { null, 0m, -5m, 5.001m };

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public async Task An_amount_that_is_missing_not_above_0_or_with_more_than_two_decimals_is_refused_without_koha(decimal? amount)
    {
        var account = new FakePatronAccountGateway();
        var patron = FinesPatrons.Patron();

        var result = await ExecuteAsync(account, "42", amount, patron);

        AssertError(result, FineErrorDefinitions.InvalidRequest);
        Assert.Empty(account.Calls);
        Assert.Equal(0, patron.Calls);
    }

    [Fact]
    public async Task Rule_2_an_invalid_patron_number_is_refused_first()
    {
        var result = await ExecuteAsync(new FakePatronAccountGateway(), "0042", amount: null);

        AssertError(result, PatronErrorDefinitions.InvalidIdentifier);
    }

    [Fact]
    public async Task Rule_1_a_patron_whom_koha_does_not_hold_is_not_found_and_the_account_is_not_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", 5m, FinesPatrons.Missing());

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error!.Metadata["id"]);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Rule_1_a_patron_of_a_staff_category_is_not_found()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", 5m, FinesPatrons.Patron("S"));

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Empty(account.Calls);
    }

    [Theory]
    [InlineData(FinesGatewayOutcome.Unavailable)]
    [InlineData(FinesGatewayOutcome.InvalidResponse)]
    public async Task A_failed_payment_is_a_koha_failure(FinesGatewayOutcome outcome)
    {
        var account = new FakePatronAccountGateway { WriteOutcome = outcome };

        var result = await ExecuteAsync(account, "42", 5m);

        Assert.Equal(outcome == FinesGatewayOutcome.Unavailable ? KohaErrorDefinitions.Unavailable : KohaErrorDefinitions.InvalidResponse, result.Error!.Definition);
        Assert.Equal(1, account.Writes);
    }

    [Fact]
    public async Task Koha_unavailable_when_the_account_is_read_writes_nothing()
    {
        var account = new FakePatronAccountGateway { Account = FinesGatewayResult<PatronAccount>.Failed(FinesGatewayOutcome.Unavailable) };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, KohaErrorDefinitions.Unavailable);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_030_5_after_the_payment_the_deferrals_of_the_charges_it_settled_are_deleted()
    {
        var account = new FakePatronAccountGateway
        {
            Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(
                5m,
                0m,
                owedCharges: new Dictionary<int, decimal> { [153] = 3m, [154] = 2m })),
        };
        var marks = new FakePatronMarkGateway();

        var result = await ExecuteAsync(account, "42", 5m, FinesPatrons.Patron(deferrals: [new(7, 153), new(8, 99)]), marks);

        Assert.True(result.IsSuccess);
        Assert.Equal(["undefer 7"], marks.Writes);
    }

    [Fact]
    public async Task Rule_030_5_a_failed_deletion_after_the_payment_changes_nothing_in_the_answer()
    {
        var account = new FakePatronAccountGateway
        {
            Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(
                5m,
                0m,
                owedCharges: new Dictionary<int, decimal> { [153] = 5m })),
        };
        var marks = new FakePatronMarkGateway { RemoveOutcome = PatronMarkOutcome.InvalidResponse };

        var result = await ExecuteAsync(account, "42", 5m, FinesPatrons.Patron(deferrals: [new(7, 153)]), marks);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, account.Writes);
    }

    private static FinesGatewayResult<PatronAccount> Account(decimal owed, decimal credit = 0m) =>
        FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(owed, credit));

    private static void AssertError(ApplicationResult<FinesRecordedResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error!.Definition);
        Assert.Equal(FineOperationNames.Pay, result.Error.Operation);
    }

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string id,
        decimal? amount,
        FakeGetPatronGateway? patron = null,
        FakePatronMarkGateway? marks = null) =>
        new PayFinesUseCase(
            new FinesPatronReader(patron ?? FinesPatrons.Patron(), FinesPatrons.Categories()),
            account,
            new DeferralCleanup(marks ?? new FakePatronMarkGateway()))
            .ExecuteAsync(new PayFinesRequest(id, amount), TestContext.Current.CancellationToken);
}
