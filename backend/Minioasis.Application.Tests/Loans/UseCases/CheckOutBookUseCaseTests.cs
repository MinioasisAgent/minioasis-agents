using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class CheckOutBookUseCaseTests
{
    /// <summary>The moment of the loan on the test Koha in brief 007, part 3, rule 7: 2026-12-08 in UTC.</summary>
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T16:21:47Z", CultureInfo.InvariantCulture);

    private static readonly GetPatronResponse Patron = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    private static readonly CheckOutBookGatewayResult CheckedOut = CheckOutBookGatewayResult.CheckedOut(
        LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00"));

    [Fact]
    public async Task Checks_out_the_book_and_returns_the_loan_with_the_dates_of_kohas_time_zone()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", "  MO-0001\t"));

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new LoanResponse("232", "1232", "MO-0001", "The Little Prince", new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 23), Overdue: false, Renewals: 0),
            result.Value);
        Assert.Equal(42, patrons.LastPatronId!.Value);
        Assert.Equal(42, checkOut.LastPatronId!.Value);
        Assert.Equal("MO-0001", checkOut.LastBarcode!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_007_1_refuses_an_invalid_barcode_without_calling_koha(string barcode)
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", barcode));

        Assert.Same(LoanErrorDefinitions.InvalidBarcode, result.Error!.Definition);
        Assert.Equal("loans.check_out", result.Error.Operation);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Fact]
    public async Task Refuses_a_body_without_a_barcode_string_without_calling_koha()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", Barcode: null));

        Assert.Same(LoanErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("")]
    public async Task Refuses_an_invalid_patron_id_before_the_body_without_calling_koha(string id)
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest(id, Barcode: null));

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Fact]
    public async Task Rule_007_2_stops_with_patron_not_found_before_any_loan_request()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound));
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("2147483647", "MO-0001"));

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
        Assert.Equal(0, checkOut.Calls);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_10_a_failed_read_of_the_patron_checks_out_nothing(GetPatronOutcome outcome, string code)
    {
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome)), checkOut, new CheckOutBookRequest("42", "MO-0001"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.check_out", result.Error.Operation);
        Assert.Equal(0, checkOut.Calls);
    }

    [Fact]
    public async Task Reports_an_unknown_barcode_with_the_trimmed_barcode()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron)),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.ItemNotFound)),
            new CheckOutBookRequest("42", " MO-9999 "));

        Assert.Same(LoanErrorDefinitions.ItemNotFound, result.Error!.Definition);
        Assert.Equal("MO-9999", result.Error.Metadata["barcode"]);
    }

    [Theory]
    [InlineData(CheckOutBookOutcome.AlreadyOnLoan, "loans.already_on_loan")]
    [InlineData(CheckOutBookOutcome.PatronExpired, "loans.patron_expired")]
    [InlineData(CheckOutBookOutcome.PatronBlocked, "loans.patron_blocked")]
    [InlineData(CheckOutBookOutcome.PatronOwes, "loans.patron_owes")]
    [InlineData(CheckOutBookOutcome.TooMany, "loans.too_many")]
    [InlineData(CheckOutBookOutcome.OnLoanToAnother, "loans.on_loan_to_another")]
    [InlineData(CheckOutBookOutcome.Reserved, "loans.reserved")]
    [InlineData(CheckOutBookOutcome.NotForLoan, "loans.not_for_loan")]
    [InlineData(CheckOutBookOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(CheckOutBookOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(CheckOutBookOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_4_and_10_each_outcome_of_the_gateway_gives_its_error(CheckOutBookOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron)),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(outcome)),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.check_out", result.Error.Operation);
        Assert.Empty(result.Error.Metadata);
    }

    [Fact]
    public async Task Rule_007_4_a_refusal_for_another_reason_names_kohas_codes_joined_by_a_comma()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron)),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Refused(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED"])),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Equal("AGE_RESTRICTION, BIBLIO_ALREADY_ISSUED", result.Error.Metadata["reasons"]);
    }

    [Fact]
    public async Task Rule_007_6_a_refusal_without_reasons_leaves_the_reasons_to_the_message()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron)),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Refused([])),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Empty(result.Error.Metadata);
    }

    private static Task<ApplicationResult<LoanResponse>> ExecuteAsync(
        FakeGetPatronGateway patrons,
        FakeCheckOutBookGateway checkOut,
        CheckOutBookRequest request) =>
        new CheckOutBookUseCase(patrons, checkOut, new FixedTimeProvider(Now)).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
