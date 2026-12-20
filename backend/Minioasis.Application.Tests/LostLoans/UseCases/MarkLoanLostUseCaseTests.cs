using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Errors;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.LostLoans.Requests;
using Minioasis.Application.LostLoans.Responses;
using Minioasis.Application.LostLoans.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.LostLoans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.LostLoans.TestDoubles.FakeLostLoanGateway;

namespace Minioasis.Application.Tests.LostLoans.UseCases;

/// <summary>
/// Marking a loan lost (brief 039, part 3), with every gateway replaced. Patron 42 has the loan 5232 of item 232, whose
/// title is 1232 and whose price is 45.90, and the multiple is 2, so the lost charge is 91.80.
/// </summary>
public sealed class MarkLoanLostUseCaseTests
{
    [Fact]
    public async Task Rule_039_5_reads_then_charges_returns_and_marks_the_copy_lost_in_this_order_each_once()
    {
        var koha = new Koha();

        var result = await koha.ExecuteAsync("42", "232");

        Assert.True(result.IsSuccess);
        Assert.Equal(new LoanMarkedLostResponse("232"), result.Value);
        Assert.Equal(
            [
                (Holds, "title 1232"),
                (Charges, "patron 42, loan 5232"),
                (AddCharge, "patron 42, loan 5232, item 232, amount 91.8"),
                (Return, "item 232"),
                (MarkLost, "title 1232, item 232"),
            ],
            koha.Gateway.Calls);
        Assert.Equal(1, koha.Patrons.Calls);
        Assert.Equal(42, koha.Loans.LastPatronId!.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_039_1_an_invalid_item_id_is_refused_without_calling_koha(string itemId)
    {
        var koha = new Koha();

        var result = await koha.ExecuteAsync("42", itemId);

        Assert.Same(LostLoanErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        koha.AssertNothingCalled();
    }

    [Fact]
    public async Task An_invalid_patron_id_is_refused_without_calling_koha()
    {
        var koha = new Koha();

        var result = await koha.ExecuteAsync("0", "232");

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        koha.AssertNothingCalled();
    }

    [Fact]
    public async Task A_patron_that_koha_does_not_have_is_not_found_and_nothing_else_is_read()
    {
        var koha = new Koha { Patrons = new FakeGetPatronGateway((GetPatronResponse?)null) };

        var result = await koha.ExecuteAsync("77", "232");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
        Assert.Equal(0, koha.Loans.Calls);
        Assert.Empty(koha.Gateway.Calls);
    }

    [Fact]
    public async Task A_patron_that_koha_removed_before_the_read_of_the_loans_is_not_found_and_nothing_is_written()
    {
        var koha = new Koha { Loans = new FakeListPatronLoansGateway(null) };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(koha.Gateway.Calls);
    }

    [Fact]
    public async Task Rule_039_2_a_book_that_is_not_on_loan_to_the_patron_is_refused_and_nothing_is_written()
    {
        var koha = new Koha
        {
            Loans = new FakeListPatronLoansGateway([LoanRecords.Loan(300, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", price: 9m)]),
        };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.Same(LostLoanErrorDefinitions.NotOnLoan, result.Error!.Definition);
        Assert.Empty(koha.Gateway.Calls);
    }

    [Fact]
    public async Task Rule_039_3_a_copy_without_a_price_is_refused_and_nothing_is_written()
    {
        var koha = new Koha { Loans = new FakeListPatronLoansGateway([Loan(price: null)]) };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.Same(LostLoanErrorDefinitions.NoPrice, result.Error!.Definition);
        Assert.Empty(koha.Gateway.Calls);
    }

    [Fact]
    public async Task Rule_039_4_a_hold_that_waits_for_a_copy_refuses_and_nothing_is_written()
    {
        var koha = new Koha
        {
            Gateway = new FakeLostLoanGateway { TitleHolds = [new TitleHold("W", Suspended: false), new TitleHold(null, Suspended: false)] },
        };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.Same(LostLoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.Equal([Holds], koha.Gateway.CallNames);
    }

    [Fact]
    public async Task Rule_039_4_a_suspended_hold_and_a_hold_with_a_copy_set_aside_do_not_refuse()
    {
        var koha = new Koha
        {
            Gateway = new FakeLostLoanGateway
            {
                TitleHolds = [new TitleHold(null, Suspended: true), new TitleHold("W", Suspended: false), new TitleHold("T", Suspended: false)],
            },
        };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.True(result.IsSuccess);
        Assert.Equal([Holds, Charges, AddCharge, Return, MarkLost], koha.Gateway.CallNames);
    }

    [Fact]
    public async Task Rule_039_5_a_loan_that_already_has_a_lost_charge_is_not_charged_again()
    {
        var koha = new Koha { Gateway = new FakeLostLoanGateway { LostCharges = [881] } };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.True(result.IsSuccess);
        Assert.Equal([Holds, Charges, Return, MarkLost], koha.Gateway.CallNames);
    }

    public static TheoryData<string, string[]> FailingSteps => new()
    {
        { Holds, [Holds] },
        { Charges, [Holds, Charges] },
        { AddCharge, [Holds, Charges, AddCharge] },
        { Return, [Holds, Charges, AddCharge, Return] },
        { MarkLost, [Holds, Charges, AddCharge, Return, MarkLost] },
    };

    [Theory]
    [MemberData(nameof(FailingSteps))]
    public async Task Rule_039_5_a_failure_of_koha_stops_the_sequence_and_is_not_repeated(string failing, string[] expected)
    {
        var koha = new Koha { Gateway = new FakeLostLoanGateway { FailingCall = failing } };

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => koha.ExecuteAsync("42", "232"));

        Assert.Same(koha.Gateway.Failure, failure);
        Assert.Equal(expected, koha.Gateway.CallNames);
    }

    [Fact]
    public async Task A_loan_whose_copy_names_no_title_is_an_unusable_answer_of_koha_and_nothing_is_written()
    {
        var loan = Loan() with
        {
            BibliographicRecordId = null
        };
        var koha = new Koha { Loans = new FakeListPatronLoansGateway([loan]) };

        var result = await koha.ExecuteAsync("42", "232");

        Assert.Same(KohaErrorDefinitions.InvalidResponse, result.Error!.Definition);
        Assert.Empty(koha.Gateway.Calls);
    }

    private static CurrentLoan Loan(decimal? price = 45.9m) =>
        LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", price: price);

    private sealed class Koha
    {
        public FakeGetPatronGateway Patrons { get; init; } = new(LoanRecords.Patron());

        public FakeListPatronLoansGateway Loans { get; init; } = new([Loan()]);

        public FakeLostLoanGateway Gateway { get; init; } = new();

        public Task<ApplicationResult<LoanMarkedLostResponse>> ExecuteAsync(string patronId, string itemId) =>
            new MarkLoanLostUseCase(Patrons, Loans, Gateway, LostBookCharges.Of("2"))
                .ExecuteAsync(new MarkLoanLostRequest(patronId, itemId), TestContext.Current.CancellationToken);

        public void AssertNothingCalled()
        {
            Assert.Equal(0, Patrons.Calls);
            Assert.Equal(0, Loans.Calls);
            Assert.Empty(Gateway.Calls);
        }
    }
}
