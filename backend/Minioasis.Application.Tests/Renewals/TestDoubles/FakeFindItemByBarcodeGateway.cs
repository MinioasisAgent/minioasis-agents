using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;

namespace Minioasis.Application.Tests.Renewals.TestDoubles;

internal sealed class FakeFindItemByBarcodeGateway(ItemId? result) : IFindItemByBarcodeGateway
{
    private int calls;

    public int Calls => calls;

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<ItemId?> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        return Task.FromResult(result);
    }
}
