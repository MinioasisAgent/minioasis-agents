using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// Answers each search with <see cref="Title"/>, or throws <see cref="Failure"/> when it is set, and records the
/// barcodes that it received.
/// </summary>
internal sealed class FakeFindTitleByBarcodeGateway : IFindTitleByBarcodeGateway
{
    public TitleOfCopy? Title
    {
        get; init;
    }

    public KohaFailedException? Failure
    {
        get; init;
    }

    public List<string> Barcodes { get; } = [];

    public Task<TitleOfCopy?> FindTitleByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Barcodes.Add(barcode.Value);
        return Failure is null ? Task.FromResult(Title) : Task.FromException<TitleOfCopy?>(Failure);
    }
}
