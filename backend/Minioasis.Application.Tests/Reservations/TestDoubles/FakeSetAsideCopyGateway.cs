using Minioasis.Application.Loans.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

/// <summary>The read of the copy and the one write of Set aside, which record the barcode they were given.</summary>
internal sealed class FakeSetAsideCopyGateway(CopyOfTitle? copy, SetAsideCopyGatewayResult result) : ISetAsideCopyGateway
{
    public List<string> Finds { get; } = [];

    public List<string> Writes { get; } = [];

    public Task<CopyOfTitle?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Finds.Add(barcode.Value);
        return Task.FromResult(copy);
    }

    public Task<SetAsideCopyGatewayResult> SetAsideAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Writes.Add(barcode.Value);
        return Task.FromResult(result);
    }
}
