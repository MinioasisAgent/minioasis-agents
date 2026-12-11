using Minioasis.Api.Tests.Loans.TestDoubles;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Results;
using System.Globalization;

namespace Minioasis.Api.Tests.Renewals.TestDoubles;

/// <summary>
/// The four gateways of the renewal capability: the read of the patron, the search by barcode, the list of loans, and
/// the renewal, answering with what the test sets and recording each call. By default they find patron 42, item 232
/// and its loan 5232, and renew it.
/// </summary>
internal sealed class FakeRenewalGateways : IGetPatronGateway, IFindItemByBarcodeGateway, IListPatronLoansGateway, IRenewLoanGateway
{
    private int calls;

    public GetPatronGatewayResult Patron
    {
        get; set;
    } = GetPatronGatewayResult.Found(new GetPatronResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false));

    public FindItemByBarcodeGatewayResult Item
    {
        get; set;
    } =
        FindItemByBarcodeGatewayResult.Found(ItemId.TryCreate(232, out var itemId) ? itemId : throw new InvalidOperationException());

    public ListPatronLoansGatewayResult Loans
    {
        get; set;
    } = ListPatronLoansGatewayResult.Listed(
    [
        FakeLoanGateways.Loan(232, "2026-12-09T00:21:46+08:00", "2099-12-23T23:59:00+08:00", renewals: 1),
    ]);

    public RenewLoanGatewayResult Renewal
    {
        get; set;
    } = RenewLoanGatewayResult.Renewed(
        new RenewedLoan(DateTimeOffset.Parse("2100-01-06T23:59:00+08:00", CultureInfo.InvariantCulture), 2));

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public int Renewals
    {
        get; private set;
    }

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public LoanId? LastLoanId
    {
        get; private set;
    }

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(Patron);
    }

    public Task<FindItemByBarcodeGatewayResult> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        return Task.FromResult(Item);
    }

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Loans);
    }

    public Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        Renewals++;
        LastLoanId = loanId;
        return Task.FromResult(Renewal);
    }
}
