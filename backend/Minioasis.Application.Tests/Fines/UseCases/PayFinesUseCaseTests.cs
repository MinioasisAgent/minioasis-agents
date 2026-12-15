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
    public async Task Rule_037_5_reads_the_account_then_the_owed_charges_and_sends_one_payment_that_names_them()
    {
        var account = new FakePatronAccountGateway { OwedCharges = Owed(Charge(153, 3m), Charge(154, 2m)) };

        var result = await ExecuteAsync(account, "42", 5.00m);

        Assert.True(result.IsSuccess);
        Assert.Equal(["account", "owed", "pay charges"], account.Calls);
        Assert.Equal(42, account.LastPatronId!.Value);
        Assert.Equal(5m, account.WrittenAmount);
        Assert.Equal([153, 154], account.PaidChargeIds);
    }

    [Fact]
    public async Task Rule_037_5_leaves_the_fines_of_books_still_on_loan_out_of_the_amount_and_the_payment()
    {
        var account = new FakePatronAccountGateway
        {
            OwedCharges = Owed(
                FakePatronAccountGateway.GrowingFineOf(4m, 4m, id: 153, checkoutId: 71),
                Charge(154, 2m),
                FakePatronAccountGateway.ChargeOf("OVERDUE", 1.5m, 1.5m, id: 155, status: "UNRETURNED"),
                FakePatronAccountGateway.ChargeOf("OVERDUE", 1m, 1m, id: 156, status: "RETURNED", checkoutId: 72)),
        };

        var result = await ExecuteAsync(account, "42", 4.5m);

        Assert.True(result.IsSuccess);
        Assert.Equal(4.5m, account.WrittenAmount);
        Assert.Equal([154, 155, 156], account.PaidChargeIds);
    }

    [Fact]
    public async Task Rule_037_5_compares_in_cents_after_rounding_the_amount_to_pay()
    {
        var account = new FakePatronAccountGateway { OwedCharges = Owed(Charge(153, 2.999999m), Charge(154, 2m)) };

        var result = await ExecuteAsync(account, "42", 5m);

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, account.WrittenAmount);
    }

    [Fact]
    public async Task Rule_037_5_nothing_to_pay_is_refused_without_a_write()
    {
        var account = new FakePatronAccountGateway { OwedCharges = Owed() };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, FineErrorDefinitions.NothingOwed);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_037_5_only_fines_of_books_still_on_loan_is_nothing_to_pay_and_writes_nothing()
    {
        var account = new FakePatronAccountGateway { OwedCharges = Owed(FakePatronAccountGateway.GrowingFineOf(4m, 4m, id: 153, checkoutId: 71)) };

        var result = await ExecuteAsync(account, "42", 4m);

        AssertError(result, FineErrorDefinitions.NothingOwed);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_037_5_a_changed_amount_is_refused_with_the_amount_to_pay_now_and_without_a_write()
    {
        // The book of charge 153 was returned after staff opened the Fines tab, so its fine can now be paid.
        var account = new FakePatronAccountGateway
        {
            OwedCharges = Owed(FakePatronAccountGateway.ChargeOf("OVERDUE", 4.5m, 4.5m, id: 153, status: "RETURNED"), Charge(154, 2m)),
        };

        var result = await ExecuteAsync(account, "42", 2m);

        AssertError(result, FineErrorDefinitions.AmountChanged);
        Assert.Equal("6.50", result.Error!.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rules_2_and_3_unapplied_credit_is_refused_before_the_charges_are_read()
    {
        var account = new FakePatronAccountGateway { Account = Account(owed: 0m, credit: 0.5m) };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
        Assert.Equal("0.50", result.Error!.Metadata["amount"]);
        Assert.Equal(["account"], account.Calls);
    }

    [Fact]
    public async Task Koha_unavailable_when_the_owed_charges_are_read_writes_nothing()
    {
        var account = new FakePatronAccountGateway
        {
            OwedCharges = FinesGatewayResult<IReadOnlyList<AccountCharge>>.Failed(FinesGatewayOutcome.Unavailable),
        };

        var result = await ExecuteAsync(account, "42", 5m);

        AssertError(result, KohaErrorDefinitions.Unavailable);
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
    public async Task Rule_030_5_after_the_payment_the_deferrals_of_the_charges_it_settled_are_deleted_and_a_growing_fine_stays_deferred()
    {
        var account = new FakePatronAccountGateway
        {
            OwedCharges = Owed(Charge(153, 3m), Charge(154, 2m), FakePatronAccountGateway.GrowingFineOf(4m, 4m, id: 155, checkoutId: 71)),
        };
        var marks = new FakePatronMarkGateway();

        var result = await ExecuteAsync(
            account,
            "42",
            5m,
            FinesPatrons.Patron(deferrals: [new(7, 153), new(8, 99), new(9, 155)]),
            marks);

        Assert.True(result.IsSuccess);
        Assert.Equal(["undefer 7"], marks.Writes);
    }

    [Fact]
    public async Task Rule_030_5_a_failed_deletion_after_the_payment_changes_nothing_in_the_answer()
    {
        var account = new FakePatronAccountGateway
        {
            OwedCharges = Owed(Charge(153, 5m)),
        };
        var marks = new FakePatronMarkGateway { RemoveOutcome = PatronMarkOutcome.InvalidResponse };

        var result = await ExecuteAsync(account, "42", 5m, FinesPatrons.Patron(deferrals: [new(7, 153)]), marks);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, account.Writes);
    }

    private static AccountCharge Charge(int id, decimal owed) => FakePatronAccountGateway.ChargeOf("MANUAL", owed, owed, id);

    private static FinesGatewayResult<IReadOnlyList<AccountCharge>> Owed(params AccountCharge[] charges) =>
        FinesGatewayResult<IReadOnlyList<AccountCharge>>.Read(charges);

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
