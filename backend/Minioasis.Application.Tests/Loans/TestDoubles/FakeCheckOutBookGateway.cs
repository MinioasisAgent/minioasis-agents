using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeCheckOutBookGateway(CheckOutBookGatewayResult result) : ICheckOutBookGateway
{
    private int calls;

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<CheckOutBookGatewayResult> CheckOutBookAsync(PatronId patronId, Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        LastBarcode = barcode;
        return Task.FromResult(result);
    }
}
