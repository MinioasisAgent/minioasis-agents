using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Renewals.TestDoubles;

/// <summary>
/// The four gateways, which by default find patron 42, item 232, and its loan, and renew it, and both renewal use cases
/// built on them. The tests of both use cases and of their shared steps use it.
/// </summary>
internal sealed class RenewalKoha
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

    public FakeGetPatronGateway Patrons { get; init; } = new(GetPatronGatewayResult.Found(LoanRecords.Patron()));

    public FakeFindItemByBarcodeGateway Items { get; init; } = new(FindItemByBarcodeGatewayResult.Found(LoanRecords.Item(232)));

    public FakeListPatronLoansGateway Loans { get; init; } = new(OneLoan);

    public FakeRenewLoanGateway Renewal { get; init; } = new(Renewed);

    public PatronStanding Standing { get; init; } = PatronStandings.Of();

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => Patrons.Calls + Items.Calls + Loans.Calls + Renewal.Calls;

    public static void AssertError(ApplicationResult<LoanResponse> result, ApplicationErrorDefinition expected, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error.Definition);
        Assert.Equal(operation, result.Error.Operation);
    }

    public Task<ApplicationResult<LoanResponse>> RenewAsync(string patronId, string itemId) =>
        new RenewLoanUseCase(Steps()).ExecuteAsync(new RenewLoanRequest(patronId, itemId), TestContext.Current.CancellationToken);

    public Task<ApplicationResult<LoanResponse>> RenewByBarcodeAsync(string patronId, string? barcode) =>
        new RenewLoanByBarcodeUseCase(Steps())
            .ExecuteAsync(new RenewLoanByBarcodeRequest(patronId, barcode), TestContext.Current.CancellationToken);

    private LoanRenewal Steps() => new(Patrons, Standing, Items, Loans, Renewal, new FixedTimeProvider(Now));
}
