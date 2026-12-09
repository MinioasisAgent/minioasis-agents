using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeLendBookGateway(LendBookGatewayResult result) : ILendBookGateway
{
    private int calls;

    public int Calls => calls;

    public MemberId? LastMemberId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<LendBookGatewayResult> LendBookAsync(MemberId memberId, Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
        LastBarcode = barcode;
        return Task.FromResult(result);
    }
}
