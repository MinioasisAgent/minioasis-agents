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
using Xunit;
using static Minioasis.Application.Tests.Renewals.TestDoubles.RenewalKoha;

namespace Minioasis.Application.Tests.Renewals.UseCases;

/// <summary>
/// The renewal by barcode of brief 021, part 3, with every gateway replaced.
/// </summary>
public sealed class RenewLoanByBarcodeUseCaseTests
{
    [Fact]
    public async Task Rule_021_3_renews_by_the_trimmed_barcode_the_loan_of_the_item_that_koha_found()
    {
        var koha = new RenewalKoha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(232))) };

        var result = await koha.RenewByBarcodeAsync("42", "  MO-0001\t");

        Assert.True(result.IsSuccess);
        Assert.Equal("232", result.Value.ItemId);
        Assert.Equal(new DateOnly(2027, 1, 8), result.Value.DueDate);
        Assert.Equal("MO-0001", koha.Items.LastBarcode!.Value);
        Assert.Equal(5232, koha.Renewal.LastLoanId!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_021_1_an_invalid_barcode_is_refused_without_calling_koha(string barcode)
    {
        var koha = new RenewalKoha();

        var result = await koha.RenewByBarcodeAsync("42", barcode);

        AssertError(result, RenewalErrorDefinitions.InvalidBarcode, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_1_a_body_without_a_barcode_string_is_refused_without_calling_koha()
    {
        var koha = new RenewalKoha();

        var result = await koha.RenewByBarcodeAsync("42", null);

        AssertError(result, RenewalErrorDefinitions.InvalidRequest, "renewals.renew_by_barcode");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_2_a_patron_that_koha_does_not_have_is_not_found_and_nothing_else_is_called()
    {
        var koha = new RenewalKoha { Patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound)) };

        var result = await koha.RenewByBarcodeAsync("77", "MO-0001");

        AssertError(result, PatronErrorDefinitions.NotFound, "renewals.renew_by_barcode");
        Assert.Equal("77", result.Error!.Metadata["id"]);
        Assert.Equal(1, koha.Calls);
    }

    [Fact]
    public async Task Rule_021_3_a_barcode_that_no_item_has_is_book_not_found_with_the_trimmed_barcode()
    {
        var koha = new RenewalKoha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Failed(FindItemByBarcodeOutcome.NotFound)) };

        var result = await koha.RenewByBarcodeAsync("42", " MO-9999 ");

        AssertError(result, RenewalErrorDefinitions.BookNotFound, "renewals.renew_by_barcode");
        Assert.Equal("MO-9999", result.Error!.Metadata["barcode"]);
        Assert.Equal(0, koha.Loans.Calls);
        Assert.Equal(0, koha.Renewal.Calls);
    }

    [Theory]
    [InlineData(FindItemByBarcodeOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(FindItemByBarcodeOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(FindItemByBarcodeOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_search_by_barcode_renews_nothing(FindItemByBarcodeOutcome outcome, string code)
    {
        var koha = new RenewalKoha { Items = new FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult.Failed(outcome)) };

        var result = await koha.RenewByBarcodeAsync("42", "MO-0001");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("renewals.renew_by_barcode", result.Error.Operation);
        Assert.Equal(0, koha.Loans.Calls);
        Assert.Equal(0, koha.Renewal.Calls);
    }
}
