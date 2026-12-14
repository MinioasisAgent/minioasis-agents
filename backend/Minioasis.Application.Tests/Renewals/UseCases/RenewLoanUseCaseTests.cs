using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Renewals.TestDoubles;
using System.Globalization;
using Xunit;
using static Minioasis.Application.Tests.Renewals.TestDoubles.RenewalKoha;

namespace Minioasis.Application.Tests.Renewals.UseCases;

/// <summary>
/// The renewal by item number of brief 021, part 3, with every gateway replaced.
/// </summary>
public sealed class RenewLoanUseCaseTests
{
    [Fact]
    public async Task Rule_021_8_renews_the_loan_of_the_item_with_the_new_due_date_and_count_from_koha()
    {
        var koha = new RenewalKoha();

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

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_021_1_an_invalid_item_id_is_refused_without_calling_koha(string itemId)
    {
        var koha = new RenewalKoha();

        var result = await koha.RenewAsync("42", itemId);

        AssertError(result, RenewalErrorDefinitions.InvalidIdentifier, "renewals.renew");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_5_a_loan_that_koha_no_longer_holds_when_it_is_renewed_is_not_on_loan()
    {
        var koha = new RenewalKoha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Failed(RenewLoanOutcome.NotOnLoan)) };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew");
    }

    [Fact]
    public async Task Rule_021_5_a_patron_that_koha_removed_before_the_read_of_the_loans_is_not_found()
    {
        var koha = new RenewalKoha { Loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound)) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.NotFound, "renewals.renew");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Theory]
    [InlineData("2026-12-11T09:59:59+08:00", true)]
    [InlineData("2026-12-11T10:00:00+08:00", false)]
    public async Task Rule_021_4_an_overdue_loan_is_refused_and_nothing_is_written(string dueAt, bool overdue)
    {
        var koha = new RenewalKoha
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
        var koha = new RenewalKoha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("renewals.renew", result.Error.Operation);
        Assert.Equal(1, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_021_6_a_refusal_for_another_reason_names_kohas_code()
    {
        var koha = new RenewalKoha { Renewal = new FakeRenewLoanGateway(RenewLoanGatewayResult.Refused("item_denied_renewal")) };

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
        var koha = new RenewalKoha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(1, koha.Calls);
    }

    [Theory]
    [InlineData(ListPatronLoansOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronLoansOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListPatronLoansOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_read_of_the_loans_renews_nothing(ListPatronLoansOutcome outcome, string code)
    {
        var koha = new RenewalKoha { Loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(outcome)) };

        var result = await koha.RenewAsync("42", "232");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_an_expired_membership_keeps_its_own_refusal_when_the_patron_also_owes()
    {
        var koha = new RenewalKoha
        {
            Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(expired: true))),
            Standing = PatronStandings.Of(80m, 50),
        };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.PatronExpired, "renewals.renew");
    }

    [Fact]
    public async Task Rule_030_3_renews_for_a_patron_who_owes_less_than_the_deposit()
    {
        var koha = new RenewalKoha { Standing = PatronStandings.Of(49.99m, 50) };

        Assert.True((await koha.RenewAsync("42", "232")).IsSuccess);
    }
}
