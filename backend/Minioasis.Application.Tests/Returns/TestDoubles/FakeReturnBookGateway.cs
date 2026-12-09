using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Results;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

internal sealed class FakeReturnBookGateway(ReturnBookGatewayResult result) : IReturnBookGateway
{
    private int calls;

    public int Calls => calls;

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        return Task.FromResult(result);
    }
}
