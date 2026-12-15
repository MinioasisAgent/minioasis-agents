using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Renewals.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Renewals.TestDoubles.RenewalKoha;

namespace Minioasis.Application.Tests.Renewals.UseCases;

/// <summary>
/// The steps that both renewal operations of brief 021, part 3, share, through both use cases, with every gateway
/// replaced.
/// </summary>
public sealed class LoanRenewalTests
{
    [Fact]
    public async Task An_invalid_patron_id_is_refused_first_on_both_routes_without_calling_koha()
    {
        var koha = new RenewalKoha();

        AssertError(await koha.RenewAsync("0", "abc"), PatronErrorDefinitions.InvalidIdentifier, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("x", null), PatronErrorDefinitions.InvalidIdentifier, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_2_an_expired_membership_renews_nothing()
    {
        var koha = new RenewalKoha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(expired: true))) };

        AssertError(await koha.RenewAsync("42", "232"), RenewalErrorDefinitions.PatronExpired, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), RenewalErrorDefinitions.PatronExpired, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
        Assert.Equal(0, koha.Items.Calls);
        Assert.Equal(0, koha.Loans.Calls);
    }

    [Fact]
    public async Task Rule_021_5_an_item_that_is_not_one_of_the_patrons_current_loans_is_not_on_loan_and_nothing_is_written()
    {
        var koha = new RenewalKoha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(999))) };

        AssertError(await koha.RenewAsync("42", "233"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0999"), RenewalErrorDefinitions.NotOnLoan, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_terminated_patron_before_the_expiration_and_any_write()
    {
        var terminated = LoanRecords.Patron(expired: true) with
        {
            Termination = new PatronTermination(null, null)
        };
        var koha = new RenewalKoha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(terminated)) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.Terminated, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), PatronErrorDefinitions.Terminated, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_patron_who_owes_the_deposit_before_any_write()
    {
        var koha = new RenewalKoha { Standing = PatronStandings.Of(50m, 50) };

        AssertError(await koha.RenewAsync("42", "232"), PatronErrorDefinitions.OwesDeposit, "renewals.renew");
        AssertError(await koha.RenewByBarcodeAsync("42", "MO-0001"), PatronErrorDefinitions.OwesDeposit, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Fact]
    public async Task Rule_036_3_refuses_a_patron_whose_balance_and_late_books_reach_the_deposit_before_any_write()
    {
        var koha = new RenewalKoha
        {
            Standing = PatronStandings.Of(45m, 50, lateFines: LateFinesReaders.WithLoans(null, LateFinesReaders.LoanDue("2026-12-02"))),
        };

        var byItem = await koha.RenewAsync("42", "232");
        var byBarcode = await koha.RenewByBarcodeAsync("42", "MO-0001");

        AssertError(byItem, PatronErrorDefinitions.LateBooksReachDeposit, "renewals.renew");
        AssertError(byBarcode, PatronErrorDefinitions.LateBooksReachDeposit, "renewals.renew_by_barcode");
        Assert.Equal("5.00", byBarcode.Error!.Metadata["late"]);
        Assert.Equal(0, koha.Renewal.Calls);
    }
}
