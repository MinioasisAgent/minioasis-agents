using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Renewals.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Renewals.UseCases;

/// <summary>
/// Both renewal operations of brief 021, part 3, through the one use case, with every gateway replaced.
/// </summary>
public sealed class RenewLoanUseCaseTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-11T02:00:00Z", CultureInfo.InvariantCulture);

    /// <summary>The loan of item 232 (loan 5232), renewed once, due on 25 December.</summary>
    private static readonly ListPatronLoansGatewayResult OneLoan = ListPatronLoansGatewayResult.Listed(
    [
        LoanRecords.Loan(300, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00", barcode: "MO-0300", title: "Other"),
        LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-25T23:59:00+08:00", renewals: 1),
    ]);

    private static readonly RenewLoanGatewayResult Renewed = RenewLoanGatewayResult.Renewed(
        new RenewedLoan(DateTimeOffset.Parse("2027-01-08T23:59:00+08:00", CultureInfo.InvariantCulture), 2));

    [Fact]
    public async Task Rule_021_8_renews_the_loan_of_the_item_with_the_new_due_date_and_count_from_koha()
    {
        var koha = new Koha();

        var result = await koha.RenewAsync("42", "232");

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new LoanResponse("232", "1232", "MO-0001", "The Little Prince", DateTimeOffset.Parse("2026-12-09T00:21:46+08:00", CultureInfo.InvariantCulture), new DateOnly(2027, 1, 8), Overdue: false, Renewals: 2, Lost: false),
            result.Value);
        Assert.Equal(5232, koha.Renewal.LastLoanId!.Value);
        Assert.Equal(42, koha.Loans.LastPatronId!.Value);
        Assert.Equal(1, koha.Renewal.Calls);
        Assert.Equal(0, koha.Items.Calls);
    }

    [Fact]
    public async Task Rule_021_3_renews_by_the_trimmed_barcode_the_loan_of_the_item_that_koha_found()
    {
        var koha = new Koha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(232))) };

        var result = await koha.RenewByBarcodeAsync("42", "  MO-0001\t");

        Assert.True(result.IsSuccess);
        Assert.Equal("232", result.Value.ItemId);
        Assert.Equal(new DateOnly(2027, 1, 8), result.Value.DueDate);
        Assert.Equal("MO-0001", koha.Items.LastBarcode!.Value);
        Assert.Equal(5232, koha.Renewal.LastLoanId!.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_021_1_an_invalid_item_id_is_refused_without_calling_koha(string itemId)
    {
        var koha = new Koha();

        var result = await koha.RenewAsync("42", itemId);

        AssertError(result, RenewalErrorDefinitions.InvalidIdentifier, "renewals.renew");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_021_1_an_invalid_barcode_is_refused_without_calling_koha(string barcode)
    {
        var koha = new Koha();

        var result = await koha.RenewByBarcodeAsync("42", barcode);

        AssertError(result, RenewalErrorDefinitions.InvalidBarcode, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_1_a_body_without_a_barcode_string_is_refused_without_calling_koha()
    {
        var koha = new Koha();

        var result = await koha.RenewByBarcodeAsync("42", null);

        AssertError(result, RenewalErrorDefinitions.InvalidRequest, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task An_invalid_patron_id_is_refused_first_on_both_routes_without_calling_koha()
    {
        var koha = new Koha();

        AssertError(await koha.RenewAsync("0", "abc"), PatronErrorDefinitions.InvalidIdentifier, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("x", null), PatronErrorDefinitions.InvalidIdentifier, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_2_a_patron_that_koha_does_not_have_is_not_found_and_nothing_else_is_called()
    {
        var koha = new Koha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound)) };

        var result = await koha.RenewByBarcodeAsync("77", "MO-0001");

        AssertError(result, PatronErrorDefinitions.NotFound, "renewals.renew_by_barcode");
        Assert.Equal("77", result.Error!.Metadata["id"]);
        Assert.Equal(1, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_2_an_expired_membership_renews_nothing()
    {
        var koha = new Koha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(expired: true))) };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.PatronExpired, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), RenewalErrorDefinitions.PatronExpired, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
        Assert.Equal(0, koha.Items.Calls);
        Assert.Equal(0, koha.Loans.Calls);
    }

    [Fact]
    public async Task Rule_021_3_a_barcode_that_no_item_has_is_book_not_found_with_the_trimmed_barcode()
    {
        var koha = new Koha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Failed(FindItemByBarcodeOutcome.NotFound)) };

        var result = await koha.RenewByBarcodeAsync("42", " MO-9999 ");

        AssertError(result, RenewalErrorDefinitions.BookNotFound, "renewals.renew_by_barcode");
        Assert.Equal("MO-9999", result.Error!.Metadata["barcode"]);
        Assert.Equal(0, koha.Loans.Calls);
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_021_5_an_item_that_is_not_one_of_the_patrons_current_loans_is_not_on_loan_and_nothing_is_written()
    {
        var koha = new Koha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(999))) };

        AssertError(await koha.RenewAsync("42", "233"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0999"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_021_5_a_loan_that_koha_no_longer_holds_when_it_is_renewed_is_not_on_loan()
    {
        var koha = new Koha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Failed(RenewLoanOutcome.NotOnLoan)) };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew");
    }

    [Fact]
    public async Task Rule_021_5_a_patron_that_koha_removed_before_the_read_of_the_loans_is_not_found()
    {
        var koha = new Koha { Loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound)) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.NotFound, "renewals.renew");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Theory]
    [InlineData("2026-12-11T09:59:59+08:00", true)]
    [InlineData("2026-12-11T10:00:00+08:00", false)]
    public async Task Rule_021_4_an_overdue_loan_is_refused_and_nothing_is_written(string dueAt, bool overdue)
    {
        var koha = new Koha
        {
            Loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(
                [LoanRecords.Loan(232, "2026-11-20T10:00:00+08:00", dueAt)])),
        };

        var result = await koha.RenewAsync("42", "232");

        if (overdue)
        {
            AssertError(result, RenewalErrorDefinitions.Overdue, "renewals.renew");
            Assert.Equal(0, koha.Renewal.Calls);
        }
        else
        {
            Assert.True(result.IsSuccess);
            Assert.Equal(1, koha.Renewal.Calls);
        }
    }

    [Theory]
    [InlineData(RenewLoanOutcome.LimitReached, "renewals.limit_reached")]
    [InlineData(RenewLoanOutcome.Reserved, "renewals.reserved")]
    [InlineData(RenewLoanOutcome.Overdue, "renewals.overdue")]
    [InlineData(RenewLoanOutcome.PatronBlocked, "renewals.patron_blocked")]
    [InlineData(RenewLoanOutcome.PatronOwes, "renewals.patron_owes")]
    [InlineData(RenewLoanOutcome.TooSoon, "renewals.too_soon")]
    [InlineData(RenewLoanOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(RenewLoanOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(RenewLoanOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_021_6_and_11_each_outcome_of_the_renewal_gives_its_error_and_the_write_is_sent_once(RenewLoanOutcome outcome, string code)
    {
        var koha = new Koha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("renewals.renew", result.Error.Operation);
        Assert.Equal(1, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_021_6_a_refusal_for_another_reason_names_kohas_code()
    {
        var koha = new Koha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Refused("item_denied_renewal")) };

        var result = await koha.RenewAsync("42", "232");

        AssertError(result, RenewalErrorDefinitions.Refused, "renewals.renew");
        Assert.Equal("item_denied_renewal", result.Error!.Metadata["reason"]);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_read_of_the_patron_renews_nothing(GetPatronOutcome outcome, string code)
    {
        var koha = new Koha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(1, koha.Calls);
    }

    [Theory]
    [InlineData(FindItemByBarcodeOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(FindItemByBarcodeOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(FindItemByBarcodeOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_search_by_barcode_renews_nothing(FindItemByBarcodeOutcome outcome, string code)
    {
        var koha = new Koha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Failed(outcome)) };

        var result = await koha.RenewByBarcodeAsync("42", "MO-0001");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("renewals.renew_by_barcode", result.Error.Operation);
        Assert.Equal(0, koha.Loans.Calls);
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Theory]
    [InlineData(ListPatronLoansOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronLoansOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListPatronLoansOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_read_of_the_loans_renews_nothing(ListPatronLoansOutcome outcome, string code)
    {
        var koha = new Koha { Loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_terminated_patron_before_the_expiration_and_any_write()
    {
        var terminated = LoanRecords.Patron(expired: true) with
        {
            Termination = new PatronTermination(null, null)
        };
        var koha = new Koha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(terminated)) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.Terminated, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), PatronErrorDefinitions.Terminated, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_patron_who_owes_the_deposit_before_any_write()
    {
        var koha = new Koha { Standing = PatronStandings.Of(50m, 50) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.OwesDeposit, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), PatronErrorDefinitions.OwesDeposit, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_an_expired_membership_keeps_its_own_refusal_when_the_patron_also_owes()
    {
        var koha = new Koha
        {
            Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(expired: true))),
            Standing = PatronStandings.Of(80m, 50),
        };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.PatronExpired, "renewals.renew");
    }

    [Fact]
    public async Task Rule_030_3_renews_for_a_patron_who_owes_less_than_the_deposit()
    {
        var koha = new Koha { Standing = PatronStandings.Of(49.99m, 50) };

        Assert.True((await koha.RenewAsync("42", "232")).IsSuccess);
    }

    private static void AssertError(ApplicationResult<LoanResponse> result, ApplicationErrorDefinition expected, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error.Definition);
        Assert.Equal(operation, result.Error.Operation);
    }

    /// <summary>The four gateways, which by default find patron 42, item 232, and its loan, and renew it.</summary>
    private sealed class Koha
    {
        public FakeGetPatronGateway Patrons { get; init; } = new(GetPatronGatewayResult.Found(LoanRecords.Patron()));

        public FakeFindItemByBarcodeGateway Items { get; init; } = new(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(232)));

        public FakeListPatronLoansGateway Loans { get; init; } = new(OneLoan);

        public FakeRenewLoanGateway Renewal { get; init; } = new(Renewed);

        /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
        public int Calls => Patrons.Calls + Items.Calls + Loans.Calls + Renewal.Calls;

        public Task<ApplicationResult<LoanResponse>> RenewAsync(string patronId, string itemId) =>
            UseCase().ExecuteAsync(new RenewLoanRequest(patronId, itemId), TestContext.Current.CancellationToken);

        public Task<ApplicationResult<LoanResponse>> RenewByBarcodeAsync(string patronId, string? barcode) =>
            UseCase().ExecuteAsync(new RenewLoanByBarcodeRequest(patronId, barcode), TestContext.Current.CancellationToken);

        public PatronStanding Standing { get; init; } = PatronStandings.Of();

        private RenewLoanUseCase UseCase() => new(Patrons, Standing, Items, Loans, Renewal, new FixedTimeProvider(Now));
    }
}
