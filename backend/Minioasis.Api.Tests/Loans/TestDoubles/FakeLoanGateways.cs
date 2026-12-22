using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using System.Globalization;

namespace Minioasis.Api.Tests.Loans.TestDoubles;

/// <summary>
/// The five gateways of the loan capability: the read of the patron, the loan, the list of loans, the read of the
/// renewals that the patron's type allows, and the read of the patron types' rules for their fine caps (brief 051, rule
/// 4), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeLoanGateways
    : IGetPatronGateway, ICheckOutBookGateway, IListPatronLoansGateway, IGetRenewalsAllowedGateway, IListPatronTypeLimitsGateway
{
    private int calls;

    /// <summary>The patron that the read returns; <c>null</c> is a patron that Koha does not have.</summary>
    public GetPatronResponse? Patron
    {
        get; set;
    } = new GetPatronResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    public CheckOutBookGatewayResult CheckOut
    {
        get; set;
    } = CheckOutBookGatewayResult.CheckedOut(
        Loan(232, "2026-12-09T00:21:46+08:00", "2099-12-23T23:59:00+08:00"));

    /// <summary>The patron's loans; <c>null</c> is a patron that Koha does not have.</summary>
    public IReadOnlyList<CurrentLoan>? Loans { get; set; } = [];

    /// <summary>The renewals that the patron's type allows; <c>null</c> is a type without a rule.</summary>
    public int? RenewalsAllowed { get; set; } = 2;

    /// <summary>The rules of the patron types, for their fine caps.</summary>
    public IReadOnlyList<PatronTypeRuleEntry> Rules { get; set; } = [];

    public string? LastPatronTypeCode
    {
        get; private set;
    }

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    /// <summary>A loan of the item, whose title has the number <paramref name="itemId"/> + 1 and whose loan has the number <paramref name="itemId"/> + 5000.</summary>
    public static CurrentLoan Loan(
        int itemId,
        string checkedOutAt,
        string dueAt,
        string? barcode = "MO-0001",
        string? title = "The Little Prince",
        int renewals = 0,
        decimal? price = null) =>
        new(
            LoanId.TryCreate(itemId + 5000, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(itemId)),
            ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)),
            itemId + 1,
            barcode,
            title,
            DateTimeOffset.Parse(checkedOutAt, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture),
            renewals,
            price);

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record(patronId);
        return Task.FromResult(Patron);
    }

    public Task<CheckOutBookGatewayResult> CheckOutBookAsync(PatronId patronId, Barcode barcode, CancellationToken cancellationToken)
    {
        Record(patronId);
        LastBarcode = barcode;
        return Task.FromResult(CheckOut);
    }

    public Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Record(patronId);
        return Task.FromResult(Loans);
    }

    public Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronTypeCode = patronTypeCode;
        return Task.FromResult(RenewalsAllowed);
    }

    public Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Rules);
    }

    private void Record(PatronId patronId)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
    }
}
