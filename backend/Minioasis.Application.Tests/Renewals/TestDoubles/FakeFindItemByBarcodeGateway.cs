using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Results;

namespace Minioasis.Application.Tests.Renewals.TestDoubles;

internal sealed class FakeFindItemByBarcodeGateway(FindItemByBarcodeGatewayResult result) : IFindItemByBarcodeGateway
{
    private int calls;

    public int Calls => calls;

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<FindItemByBarcodeGatewayResult> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        return Task.FromResult(result);
    }
}
