using Minioasis.Application.Loans.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>Answers each search with <paramref name="result"/> and records the barcodes that it received.</summary>
internal sealed class FakeFindTitleByBarcodeGateway(TitleOfCopy? result) : IFindTitleByBarcodeGateway
{
    public List<string> Barcodes { get; } = [];

    public Task<TitleOfCopy?> FindTitleByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Barcodes.Add(barcode.Value);
        return Task.FromResult(result);
    }
}
