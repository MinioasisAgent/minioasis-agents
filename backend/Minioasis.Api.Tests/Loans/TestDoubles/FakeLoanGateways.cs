using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using System.Globalization;

namespace Minioasis.Api.Tests.Loans.TestDoubles;

/// <summary>
/// The three gateways of the loan capability: the read of the member, the loan, and the list of loans, answering with
/// what the test sets and recording each call.
/// </summary>
internal sealed class FakeLoanGateways : IGetMemberGateway, ILendBookGateway, IListMemberLoansGateway
{
    private int calls;

    public GetMemberGatewayResult Member
    {
        get; set;
    } = GetMemberGatewayResult.Found(new GetMemberResponse(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", MemberGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null));

    public LendBookGatewayResult Lend
    {
        get; set;
    } = LendBookGatewayResult.Lent(
        Loan(232, "2026-12-09T00:21:46+08:00", "2099-12-23T23:59:00+08:00"));

    public ListMemberLoansGatewayResult Loans { get; set; } = ListMemberLoansGatewayResult.Listed([]);

    /// <summary>The number of calls to any of the gateways, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public MemberId? LastMemberId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public static CurrentLoan Loan(int itemId, string checkedOutAt, string dueAt, string? barcode = "MO-0001", string? title = "The Little Prince") =>
        new(
            ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)),
            itemId + 1,
            barcode,
            title,
            DateTimeOffset.Parse(checkedOutAt, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture));

    public Task<GetMemberGatewayResult> GetMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Record(memberId);
        return Task.FromResult(Member);
    }

    public Task<LendBookGatewayResult> LendBookAsync(MemberId memberId, Barcode barcode, CancellationToken cancellationToken)
    {
        Record(memberId);
        LastBarcode = barcode;
        return Task.FromResult(Lend);
    }

    public Task<ListMemberLoansGatewayResult> ListMemberLoansAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Record(memberId);
        return Task.FromResult(Loans);
    }

    private void Record(MemberId memberId)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
    }
}
